using System.Reflection;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace Core.Bootstrap;

// MVC discovers the controllers of every referenced lib, also of parts the app didn't add
internal sealed class UnusedControllersConvention(IReadOnlyCollection<Assembly> unusedAssemblies) : IApplicationModelConvention
{
    public void Apply(ApplicationModel application)
    {
        var unused = application.Controllers
            .Where(c => unusedAssemblies.Contains(c.ControllerType.Assembly))
            .ToList();

        foreach (var controller in unused)
            application.Controllers.Remove(controller);
    }
}
