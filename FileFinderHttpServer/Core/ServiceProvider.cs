namespace FileFinderHttpServer.Core;

public enum ServiceLifetime 
{ 
    Singleton, 
    Transient 
}

public sealed class ServiceDescriptor
{
    public required Type ServiceType { get; init; }
    public Type? ImplementationType { get; init; }
    public object? ImplementationInstance { get; init; }
    public Func<IServiceProvider, object>? ImplementationFactory { get; init; }
    public ServiceLifetime Lifetime { get; init; } = ServiceLifetime.Singleton;
}

public sealed class ServiceCollection
{
    private readonly List<ServiceDescriptor> _descriptors = new();

    public ServiceCollection AddSingleton<T>() where T : class => AddSingleton(typeof(T));
    public ServiceCollection AddTransient<T>() where T : class => AddTransient(typeof(T));
    public ServiceCollection AddSingleton<TService, TImpl>() where TImpl : TService => AddSingleton(typeof(TService), typeof(TImpl));
    public ServiceCollection AddTransient<TService, TImpl>() where TImpl : TService => AddTransient(typeof(TService), typeof(TImpl));
    public ServiceCollection AddSingleton<T>(T instance)
    {
        _descriptors.Add(new ServiceDescriptor { ServiceType = typeof(T), ImplementationInstance = instance, Lifetime = ServiceLifetime.Singleton });
        return this;
    }
    public ServiceCollection AddSingleton(Type service)
    {
        _descriptors.Add(new ServiceDescriptor { ServiceType = service, ImplementationType = service, Lifetime = ServiceLifetime.Singleton });
        return this;
    }
    public ServiceCollection AddSingleton(Type abstraction, Type impl)
    {
        _descriptors.Add(new ServiceDescriptor { ServiceType = abstraction, ImplementationType = impl, Lifetime = ServiceLifetime.Singleton });
        return this;
    }
    public ServiceCollection AddTransient(Type impl)
    {
        _descriptors.Add(new ServiceDescriptor { ServiceType = impl, ImplementationType = impl, Lifetime = ServiceLifetime.Transient });
        return this;
    }
    public ServiceCollection AddTransient(Type abstraction, Type impl)
    {
        _descriptors.Add(new ServiceDescriptor { ServiceType = abstraction, ImplementationType = impl, Lifetime = ServiceLifetime.Transient });
        return this;
    }

    public ServiceProvider BuildServiceProvider() => new ServiceProvider(_descriptors);
}

public sealed class ServiceProvider : IServiceProvider, IDisposable
{
    private readonly Dictionary<Type, object> _singletons = new();
    private readonly Dictionary<Type, bool> _creationStack = new();
    private readonly List<ServiceDescriptor> _descriptors;
    private bool _disposed;

    public ServiceProvider(List<ServiceDescriptor> descriptors) { _descriptors = descriptors; }

    public object? GetService(Type serviceType)
    {
        if (serviceType == typeof(IServiceProvider)) return this;
        var descriptor = _descriptors.LastOrDefault(x => x.ServiceType == serviceType)
                         ?? _descriptors.LastOrDefault(x => x.ImplementationType == serviceType);
        if (descriptor is null) return null;
        if (descriptor.ImplementationInstance is not null) return descriptor.ImplementationInstance;
        if (descriptor.Lifetime == ServiceLifetime.Singleton && _singletons.TryGetValue(serviceType, out var existing)) return existing;
        var instance = CreateInstance(descriptor);
        if (descriptor.Lifetime == ServiceLifetime.Singleton) _singletons[serviceType] = instance!;
        return instance;
    }

    private object? CreateInstance(ServiceDescriptor descriptor)
    {
        if (descriptor.ImplementationFactory is not null) return descriptor.ImplementationFactory(this);
        var implType = descriptor.ImplementationType ?? descriptor.ServiceType;
        if (!_creationStack.TryAdd(implType!, true)) throw new InvalidOperationException($"Circular dependency detected: {implType}");
        try
        {
            var ctor = implType!
                .GetConstructors()
                .OrderByDescending(c => c.GetParameters().Length)
                .FirstOrDefault() ?? throw new InvalidOperationException($"No public constructors found for {implType}");
            var args = ctor.GetParameters()
                .Select(p => GetService(p.ParameterType) ?? throw new InvalidOperationException($"Cannot resolve dependency: {p.ParameterType.Name}"))
                .ToArray();
            return Activator.CreateInstance(implType, args);
        }
        finally
        {
            _creationStack.Remove(implType!);
        }
    }

    public T GetRequiredService<T>() => (T)(GetService(typeof(T)) ?? throw new InvalidOperationException($"Service {typeof(T)} not registered"));
    public object GetRequiredService(Type type) => GetService(type) ?? throw new InvalidOperationException($"Service {type} not registered and cannot be constructed.");

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var inst in _singletons.Values) if (inst is IDisposable d) d.Dispose();
        _singletons.Clear();
    }
}

