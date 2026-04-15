using System;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;

namespace BimGenerator
{
    /// <summary>
    /// This is the command class. 
    /// Typing "_HelloBimPlane" in the Rhino command line will run this command.
    /// </summary>
    public class BimGeneratorCommand : Command
    {
        public BimGeneratorCommand()
        {
            Instance = this;
        }

        public static BimGeneratorCommand Instance { get; private set; }

        public override string EnglishName => "HelloBimPlane";

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            // Print a welcome message in the Rhino command prompt
            RhinoApp.WriteLine("Running Dev3 Week 1: Creating a Plane.");

            // Create a plane surface representing the World XY coordinate plane
            // We use an interval to give the plane physical size (from -10 to +10 on X and Y)
            Plane rootPlane = Plane.WorldXY;
            Interval bounds = new Interval(-10, 10);
            PlaneSurface myFirstPlane = new PlaneSurface(rootPlane, bounds, bounds);

            // Add the geometry to the Rhino document if it is valid
            if (myFirstPlane.IsValid)
            {
                doc.Objects.AddSurface(myFirstPlane);
                doc.Views.Redraw(); // Redraw viewports to show the newly added plane
                RhinoApp.WriteLine("Success: Plane added at origin.");
                return Result.Success;
            }

            RhinoApp.WriteLine("Error: Failed to create Plane.");
            return Result.Failure;
        }
    }
}
