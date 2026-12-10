using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace HMS.Controllers
{
    // Groups controllers for Swagger by the folder they live in: the nearest folder whose name ends with "Module".
    //   Modules/Transaction Objects/Booking Module/Controllers/BookingsController.cs  ->  "Booking Module"
    //
    // Nothing to add to controllers: the source file of each controller is read from the debug symbols (PDB)
    // at startup. Create a new "X Module" folder with a controller in it and it shows up in the Swagger dropdown.
    // Controllers outside any "X Module" folder (or every controller, without a PDB) go under "Other",
    // which only appears in the dropdown when there are such controllers.
    public sealed class ModuleFolders
    {
        public const string Other = "Other";

        private readonly Dictionary<Type, string> _moduleOf = new();
        private readonly List<Type> _controllers;

        public ModuleFolders(Assembly assembly, ILogger? logger = null)
        {
            _controllers = assembly.GetTypes()
                .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(t))
                .ToList();

            var methodFiles = ReadMethodSourceFiles(assembly, logger);
            if (methodFiles.Count == 0) return;

            foreach (var type in assembly.GetTypes().Where(t => typeof(ControllerBase).IsAssignableFrom(t)))
            {
                var file = type.GetMembers(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                    .OfType<MethodBase>()
                    .Select(m => methodFiles.GetValueOrDefault(m.MetadataToken))
                    .FirstOrDefault(f => f is not null);
                if (file is not null && FindModuleFolder(file) is string module)
                    _moduleOf[type] = module;
            }
        }

        // "Booking Module", or null when the controller isn't inside an "X Module" folder
        public string? ModuleOf(Type controller) =>
            _moduleOf.TryGetValue(controller, out var m) ? m
            : controller.BaseType is { } b && b != typeof(ControllerBase) ? ModuleOf(b)   // e.g. a base class's folder
            : null;

        // "booking-module": the OpenAPI document name (/openapi/booking-module.json)
        public static string DocumentName(string module) =>
            string.Join("-", module.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));

        // The module a controller is shown under in Swagger ("Other" if it isn't in an "X Module" folder)
        public string GroupOf(Type controller) => ModuleOf(controller) ?? Other;

        // One entry per module folder, A to Z (the first one opens by default), plus "Other" if needed
        public IReadOnlyList<(string Name, string Title)> Documents()
        {
            var modules = _moduleOf.Values.Distinct().OrderBy(m => m).ToList();
            if (_controllers.Any(c => ModuleOf(c) is null))
                modules.Add(Other);
            return modules.Select(m => (DocumentName(m), m)).ToList();
        }

        public static string? FindModuleFolder(string path)
        {
            // (an explicit array: Split('/', '\\', options) would treat '\\' as a count)
            var parts = path.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
            for (var i = parts.Length - 2; i >= 0; i--)   // walk up from the file's own folder
                if (parts[i].Length > "Module".Length && parts[i].EndsWith("Module", StringComparison.OrdinalIgnoreCase))
                    return parts[i];
            return null;
        }

        // Method token -> source file, from the portable PDB next to (or embedded in) the assembly
        private static Dictionary<int, string> ReadMethodSourceFiles(Assembly assembly, ILogger? logger)
        {
            var result = new Dictionary<int, string>();
            try
            {
                using var pe = new PEReader(File.OpenRead(assembly.Location));
                if (!pe.TryOpenAssociatedPortablePdb(assembly.Location, p => File.Exists(p) ? File.OpenRead(p) : null, out var provider, out _)
                    || provider is null)
                {
                    logger?.LogWarning("No PDB found for {Assembly}: Swagger shows every endpoint under 'Other'.", assembly.GetName().Name);
                    return result;
                }

                using (provider)
                {
                    var pdb = provider.GetMetadataReader();
                    foreach (var handle in pdb.MethodDebugInformation)
                    {
                        var info = pdb.GetMethodDebugInformation(handle);
                        var document = info.Document.IsNil
                            ? info.GetSequencePoints().Select(s => s.Document).FirstOrDefault(d => !d.IsNil)
                            : info.Document;
                        if (document.IsNil) continue;

                        var token = MetadataTokens.GetToken(handle.ToDefinitionHandle());
                        result[token] = pdb.GetString(pdb.GetDocument(document).Name);
                    }
                }
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Could not read the PDB: Swagger shows every endpoint under 'Other'.");
            }
            return result;
        }
    }

    // Puts each controller's endpoints in its module's Swagger document
    public sealed class ModuleFolderConvention : IControllerModelConvention
    {
        private readonly ModuleFolders _modules;
        public ModuleFolderConvention(ModuleFolders modules) => _modules = modules;

        public void Apply(ControllerModel controller)
        {
            controller.ApiExplorer.GroupName ??= ModuleFolders.DocumentName(_modules.GroupOf(controller.ControllerType.AsType()));
        }
    }
}
