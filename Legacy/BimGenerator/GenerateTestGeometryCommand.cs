using System;
using System.Collections.Generic;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.DocObjects;

namespace BimGenerator
{
    public class GenerateTestGeometryCommand : Command
    {
        public GenerateTestGeometryCommand()
        {
            Instance = this;
        }

        public static GenerateTestGeometryCommand Instance { get; private set; }

        public override string EnglishName => "TestPcoBRepGen";

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            RhinoApp.WriteLine("Running Dev3 Week 2: BRep Generation & Boundary Trimming.");

            var testData = MockDataFactory.GetMockData();
            double tolerance = doc.ModelAbsoluteTolerance;
            int successCount = 0;

            foreach (var segment in testData)
            {
                // 1. Reconstruct Plane
                Plane plane = GeometryBuilder.CreatePlaneFromCoefficients(segment.A, segment.B, segment.C, segment.D);

                // 2. Generate Boundary Curve
                PolylineCurve boundary = GeometryBuilder.CreateBoundaryCurve(segment.BoundaryPoints);
                if (boundary == null)
                {
                    RhinoApp.WriteLine($"Failed to create boundary curve for {segment.Label}.");
                    continue;
                }

                // 3. Trim surface (Plane-to-BRep)
                Brep faceBrep = GeometryBuilder.CreateTrimmedSurface(boundary, tolerance);
                if (faceBrep == null)
                {
                    RhinoApp.WriteLine($"Failed to create planar Brep for {segment.Label}.");
                    continue;
                }

                // 4. Extrude if needed
                Brep finalBrep = faceBrep;
                double thickness = 0.2; // 20cm thickness by default

                // Generate full solid geometry and organize layers
                System.Drawing.Color layerColor;
                string layerName;

                if (segment.Label == "Wall")
                {
                    finalBrep = GeometryBuilder.CreateSolidWall(faceBrep, plane.Normal, thickness);
                    layerColor = System.Drawing.Color.Red;
                    layerName = "PCO_Walls";
                }
                else if (segment.Label == "Floor")
                {
                    finalBrep = GeometryBuilder.CreateSolidWall(faceBrep, -plane.Normal, thickness); // extrude down
                    layerColor = System.Drawing.Color.Blue;
                    layerName = "PCO_Floors";
                }
                else if (segment.Label == "Ceiling")
                {
                    finalBrep = GeometryBuilder.CreateSolidWall(faceBrep, plane.Normal, thickness); // extrude up
                    layerColor = System.Drawing.Color.LightBlue;
                    layerName = "PCO_Ceilings";
                }
                else
                {
                    layerColor = System.Drawing.Color.Gray;
                    layerName = "PCO_Unclassified";
                }

                // Add to Rhino document
                if (finalBrep != null && finalBrep.IsValid)
                {
                    // Create layer if not exists
                    int layerIndex = doc.Layers.Find(layerName, true);
                    if (layerIndex < 0)
                    {
                        var newLayer = new Layer { Name = layerName, Color = layerColor };
                        layerIndex = doc.Layers.Add(newLayer);
                    }

                    ObjectAttributes attributes = new ObjectAttributes
                    {
                        LayerIndex = layerIndex
                    };

                    doc.Objects.AddBrep(finalBrep, attributes);
                    successCount++;
                }
                else
                {
                    RhinoApp.WriteLine($"Failed to generate solid geometry for {segment.Label}.");
                }
            }

            if (successCount > 0)
            {
                doc.Views.Redraw();
                RhinoApp.WriteLine($"Successfully generated {successCount} Brep elements.");
                return Result.Success;
            }

            return Result.Failure;
        }
    }
}
