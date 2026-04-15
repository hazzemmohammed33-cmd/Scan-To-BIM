using System;
using Rhino;

namespace BimGenerator
{
    /// <summary>
    /// This is the primary plugin class.
    /// Every Rhino plugin must have exactly ONE class that inherits from Rhino.PlugIns.PlugIn.
    /// It handles the loading and initialization of your commands.
    /// </summary>
    public class BimGeneratorPlugin : Rhino.PlugIns.PlugIn
    {
        public BimGeneratorPlugin()
        {
            Instance = this;
        }

        // A static instance is provided so you can access plugin-wide properties if needed.
        public static BimGeneratorPlugin Instance { get; private set; }

        // You can override methods here later (e.g. OnLoad, OnShutdown)
    }
}
