> **ARCHIVED — 2026-04-15**  
> This project is no longer part of the active solution (`PointCloudPipeline.slnx`).  
> It is preserved here as a Rhino plugin proof-of-concept from Dev3 Week 1–2.  
> Future BIM output will use a JSON → Revit path via the MCP server (Phase 7, Milestone M5.4).  
> To restore: move `BimGenerator/` back to the project root and re-add it to the `.slnx` file.

---

# Dev3 Week 1 Notes & Run Guide

**Welcome to your brand new Rhino plugin project.**

## What files were created?
1. **`BimGenerator.csproj`**: The project file. We explicitly instructed it to use `.NET Framework 4.8` (since Rhino 7 uses it) and attached a link to the `RhinoCommon` NuGet package. You'll notice it exports a `.rhp` extension instead of `.dll`.
2. **`BimGeneratorPlugin.cs`**: The main entry point to register your plugin inside Rhino's system.
3. **`BimGeneratorCommand.cs`**: The brain for this week's task. It contains a single command named `HelloBimPlane` which draws a standard 20x20 plane on the coordinate origin.
4. **`PointCloudPipeline.slnx` (modified)**: This solution file now officially tracks your `BimGenerator` project alongside the other devs' projects.

## Missing RhinoCommon references?
You do *not* need to manually dig for DLL files on your hard drive anymore. The scaffolding pulls `RhinoCommon` from **NuGet** (the C# package manager) straight via the internet just by having it described in the `.csproj`. Visual Studio will download it automatically when you load the project or build it.

## How to Run & Verify

1. Open `PointCloudPipeline.slnx` in **Visual Studio 2022**.
2. Right-click the **BimGenerator** project and go to `Properties` -> `Debug`.
3. Set **Start external program** and point it to where `Rhino.exe` lives on your machine (usually `C:\Program Files\Rhino 7\System\Rhino.exe`).
4. Press **F5** (Start Debugging).
5. When Rhino opens, drag your compiled `BimGenerator.rhp` file (from the `BimGenerator\bin\Debug\net48\` folder) into the Rhino viewport to install it on the first launch.
6. Type `HelloBimPlane` and press Enter.
7. You should see a plane rendered at the origin. Success!
