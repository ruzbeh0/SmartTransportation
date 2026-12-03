using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using SmartTransportation.Patches;

internal static class Program
{
    private static int Main(string[] args)
    {
        string managedPath = args.Length == 0
            ? @"C:\Program Files (x86)\Steam\steamapps\common\Cities Skylines II\Cities2_Data\Managed"
            : Path.GetFullPath(args[0]);
        if (!File.Exists(Path.Combine(managedPath, "Game.dll")))
        {
            Console.Error.WriteLine("Game.dll not found in " + managedPath);
            return 2;
        }

        AppDomain.CurrentDomain.AssemblyResolve += (sender, eventArgs) =>
        {
            string name = new AssemblyName(eventArgs.Name).Name;
            string path = Path.Combine(managedPath, name + ".dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        };

        try
        {
            Validate();
            Console.WriteLine("PASS: production VehicleCountSection compatibility checks against installed Game/Unity/Colossal metadata.");
            Console.WriteLine("Managed assemblies: " + managedPath);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }

    // Keep game-dependent metadata resolution after the AssemblyResolve handler
    // has been registered. No game system or Unity object is constructed.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Validate() => VehicleCountSectionCompatibility.Validate();
}
