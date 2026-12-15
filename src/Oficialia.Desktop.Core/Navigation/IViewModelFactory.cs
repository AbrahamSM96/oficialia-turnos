namespace Oficialia.Desktop.Core.Navigation;

// Factory pattern (CLAUDE.md): creates ViewModels with everything they need already
// injected. Navigation asks "give me a DocumentsPageViewModel" without knowing how to
// build one. The WPF project implements it on top of the DI container; tests use a
// simple fake.
public interface IViewModelFactory
{
    T Create<T>() where T : class;

    object Create(Type viewModelType);
}
