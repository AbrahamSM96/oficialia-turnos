using Microsoft.Extensions.DependencyInjection;
using Oficialia.Desktop.Core.Navigation;

namespace Oficialia.Desktop;

// Factory pattern: builds ViewModels from the DI container, which fills their
// constructor parameters (IApiClient, SessionContext...) automatically.
public sealed class ServiceProviderViewModelFactory(IServiceProvider services) : IViewModelFactory
{
    public T Create<T>() where T : class => services.GetRequiredService<T>();

    public object Create(Type viewModelType) => services.GetRequiredService(viewModelType);
}
