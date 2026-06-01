using FileFinderHttpServer.Core;
using Microsoft.Extensions.DependencyInjection;
using ServiceCollection = FileFinderHttpServer.Core.ServiceCollection;

namespace FileFinderHttpServer.Helpers;

public static class ControllerProviderExt
{
    public static IServiceProvider UseControllers(this IServiceProvider sp)
    {
        var routeTable = sp.GetRequiredService<RouteTable>();
        var controllers = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(a => a.GetTypes())
            .Where(t => t is { IsClass: true, IsAbstract: false } && t.Name.EndsWith("Controller"))
            .ToArray();
        routeTable.BuildFromControllers(controllers);
        return sp;
        
    }

    public static ServiceCollection AddControllers(this ServiceCollection services)
    {
        var controllers = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(a => a.GetTypes())
            .Where(t => t is { IsClass: true, IsAbstract: false } && t.Name.EndsWith("Controller"))
            .ToArray();
        foreach (var controller in controllers)
        {
            services.AddSingleton(controller);
        }
        return services;
    }
}
