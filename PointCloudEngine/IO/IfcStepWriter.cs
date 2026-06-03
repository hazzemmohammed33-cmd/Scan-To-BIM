using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using PointCloudEngine.Bim;

namespace PointCloudEngine.IO
{
    public static class IfcStepWriter
    {
        private const string GuidAlphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_$";

        public static void Write(
            string filePath,
            IReadOnlyList<BimExportCandidate> candidates,
            string projectName)
        {
            ArgumentNullException.ThrowIfNull(candidates);

            string? directory = Path.GetDirectoryName(Path.GetFullPath(filePath));
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var step = new StepBuilder();
            int person = step.Add("IFCPERSON($,$,'ScanToBIM',$,$,$,$,$)");
            int organization = step.Add("IFCORGANIZATION($,'ScanToBIM',$,$,$)");
            int personAndOrg = step.Add($"IFCPERSONANDORGANIZATION(#{person},#{organization},$)");
            int application = step.Add($"IFCAPPLICATION(#{organization},'1.0','PointCloudPipeline','PointCloudPipeline')");
            int ownerHistory = step.Add(
                $"IFCOWNERHISTORY(#{personAndOrg},#{application},$,.ADDED.,$,$,$,{DateTimeOffset.UtcNow.ToUnixTimeSeconds()})");

            int dirZ = step.Add("IFCDIRECTION((0.,0.,1.))");
            int dirX = step.Add("IFCDIRECTION((1.,0.,0.))");
            int origin = step.Add("IFCCARTESIANPOINT((0.,0.,0.))");
            int worldPlacement = step.Add($"IFCAXIS2PLACEMENT3D(#{origin},#{dirZ},#{dirX})");
            int representationContext = step.Add(
                $"IFCGEOMETRICREPRESENTATIONCONTEXT($,'Model',3,1.E-05,#{worldPlacement},$)");
            int lengthUnit = step.Add("IFCSIUNIT(*,.LENGTHUNIT.,$,.METRE.)");
            int angleUnit = step.Add("IFCSIUNIT(*,.PLANEANGLEUNIT.,$,.RADIAN.)");
            int solidAngleUnit = step.Add("IFCSIUNIT(*,.SOLIDANGLEUNIT.,$,.STERADIAN.)");
            int unitAssignment = step.Add($"IFCUNITASSIGNMENT((#{lengthUnit},#{angleUnit},#{solidAngleUnit}))");

            int project = step.Add(
                $"IFCPROJECT('{IfcGuid(projectName + ":project")}',#{ownerHistory},{Str(projectName)},$,$,$,$,(#{representationContext}),#{unitAssignment})");
            int sitePlacement = AddLocalPlacement(step, null, dirZ, dirX, 0f, 0f, 0f);
            int site = step.Add(
                $"IFCSITE('{IfcGuid(projectName + ":site")}',#{ownerHistory},'Default Site',$,$,#{sitePlacement},$,$,.ELEMENT.,$,$,$,$,$)");
            int buildingPlacement = AddLocalPlacement(step, sitePlacement, dirZ, dirX, 0f, 0f, 0f);
            int building = step.Add(
                $"IFCBUILDING('{IfcGuid(projectName + ":building")}',#{ownerHistory},'Scan-to-BIM Building',$,$,#{buildingPlacement},$,$,.ELEMENT.,$,$,$)");
            int storeyPlacement = AddLocalPlacement(step, buildingPlacement, dirZ, dirX, 0f, 0f, 0f);
            int storey = step.Add(
                $"IFCBUILDINGSTOREY('{IfcGuid(projectName + ":storey")}',#{ownerHistory},'Level 01',$,$,#{storeyPlacement},$,$,.ELEMENT.,0.)");

            step.Add($"IFCRELAGGREGATES('{IfcGuid(projectName + ":project-site")}',#{ownerHistory},'Project spatial decomposition',$,#{project},(#{site}))");
            step.Add($"IFCRELAGGREGATES('{IfcGuid(projectName + ":site-building")}',#{ownerHistory},'Site spatial decomposition',$,#{site},(#{building}))");
            step.Add($"IFCRELAGGREGATES('{IfcGuid(projectName + ":building-storey")}',#{ownerHistory},'Building spatial decomposition',$,#{building},(#{storey}))");

            var productIds = new List<int>();
            foreach (BimExportCandidate candidate in candidates)
            {
                productIds.Add(AddProduct(step, candidate, ownerHistory, storeyPlacement, representationContext, dirZ, dirX));
            }

            if (productIds.Count > 0)
            {
                step.Add(
                    $"IFCRELCONTAINEDINSPATIALSTRUCTURE('{IfcGuid(projectName + ":storey-contains")}',#{ownerHistory},'Storey containment',$,{StepList(productIds)},#{storey})");
            }

            var file = new StringBuilder();
            file.AppendLine("ISO-10303-21;");
            file.AppendLine("HEADER;");
            file.AppendLine("FILE_DESCRIPTION(('ViewDefinition [CoordinationView]'),'2;1');");
            file.AppendLine(
                $"FILE_NAME({Str(Path.GetFileName(filePath))},{Str(DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture))},('ScanToBIM'),('PointCloudPipeline'),'PointCloudPipeline','PointCloudPipeline','');");
            file.AppendLine("FILE_SCHEMA(('IFC4'));");
            file.AppendLine("ENDSEC;");
            file.AppendLine("DATA;");
            file.Append(step.Data);
            file.AppendLine("ENDSEC;");
            file.AppendLine("END-ISO-10303-21;");

            File.WriteAllText(filePath, file.ToString());
        }

        private static int AddProduct(
            StepBuilder step,
            BimExportCandidate candidate,
            int ownerHistory,
            int parentPlacement,
            int representationContext,
            int dirZ,
            int dirX)
        {
            BimBoxGeometry geometry = candidate.Geometry;
            int placement = AddLocalPlacement(
                step,
                parentPlacement,
                dirZ,
                dirX,
                geometry.MinX,
                geometry.MinY,
                geometry.MinZ);
            int profile = step.Add(
                $"IFCRECTANGLEPROFILEDEF(.AREA.,{Str(candidate.BimObjectId + " profile")},$,{N(geometry.SizeX)},{N(geometry.SizeY)})");
            int solid = step.Add($"IFCEXTRUDEDAREASOLID(#{profile},$,#{dirZ},{N(geometry.SizeZ)})");
            int shape = step.Add($"IFCSHAPEREPRESENTATION(#{representationContext},'Body','SweptSolid',(#{solid}))");
            int productShape = step.Add($"IFCPRODUCTDEFINITIONSHAPE($,$,(#{shape}))");
            string name = $"{candidate.Category} {candidate.SegmentIndex:D6}";
            string tag = $"segment_{candidate.SegmentIndex:D6}";
            string predefined = string.IsNullOrWhiteSpace(candidate.IfcPredefinedType)
                ? "$"
                : $".{candidate.IfcPredefinedType}.";

            return candidate.IfcEntity switch
            {
                "IfcWall" => step.Add(
                    $"IFCWALL('{IfcGuid(candidate.BimObjectId)}',#{ownerHistory},{Str(name)},$,$,#{placement},#{productShape},{Str(tag)},{predefined})"),
                "IfcSlab" => step.Add(
                    $"IFCSLAB('{IfcGuid(candidate.BimObjectId)}',#{ownerHistory},{Str(name)},$,$,#{placement},#{productShape},{Str(tag)},{predefined})"),
                "IfcCovering" => step.Add(
                    $"IFCCOVERING('{IfcGuid(candidate.BimObjectId)}',#{ownerHistory},{Str(name)},$,$,#{placement},#{productShape},{Str(tag)},{predefined})"),
                "IfcColumn" => step.Add(
                    $"IFCCOLUMN('{IfcGuid(candidate.BimObjectId)}',#{ownerHistory},{Str(name)},$,$,#{placement},#{productShape},{Str(tag)},{predefined})"),
                _ => throw new InvalidOperationException($"Unsupported IFC entity: {candidate.IfcEntity}")
            };
        }

        private static int AddLocalPlacement(
            StepBuilder step,
            int? parentPlacement,
            int dirZ,
            int dirX,
            float x,
            float y,
            float z)
        {
            int point = step.Add($"IFCCARTESIANPOINT(({N(x)},{N(y)},{N(z)}))");
            int axis = step.Add($"IFCAXIS2PLACEMENT3D(#{point},#{dirZ},#{dirX})");
            return step.Add($"IFCLOCALPLACEMENT({(parentPlacement.HasValue ? $"#{parentPlacement.Value}" : "$")},#{axis})");
        }

        private static string IfcGuid(string seed)
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
            Span<char> chars = stackalloc char[22];
            for (int i = 0; i < chars.Length; i++)
            {
                chars[i] = GuidAlphabet[bytes[i] & 0x3F];
            }

            return new string(chars);
        }

        private static string StepList(IEnumerable<int> ids) =>
            "(" + string.Join(",", ids.Select(id => $"#{id}")) + ")";

        private static string Str(string value) =>
            "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";

        private static string N(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                value = 0f;
            }

            return value.ToString("0.######", CultureInfo.InvariantCulture);
        }

        private sealed class StepBuilder
        {
            private readonly StringBuilder _data = new();
            private int _nextId = 1;

            public string Data => _data.ToString();

            public int Add(string body)
            {
                int id = _nextId++;
                _data.Append('#').Append(id).Append('=').Append(body).AppendLine(";");
                return id;
            }
        }
    }
}
