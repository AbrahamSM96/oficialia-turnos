using Oficialia.Shared.Documents;

namespace Oficialia.Desktop.Core.Services;

// Spanish (es-MX) texts that ViewModels produce (errors, menu titles). They live here
// because ViewModels cannot read WPF resource dictionaries; fixed texts of the screens
// live in Oficialia.Desktop/Resources/Strings.xaml. Keep all user-facing wording in
// these two places, never scattered in code.
public static class UiText
{
    // Connection / generic errors.
    public const string ServerUnreachable = "No se pudo conectar con el servidor. Revisa la red e intenta de nuevo.";
    public const string UnexpectedError = "Ocurrió un error inesperado. Intenta de nuevo.";
    public const string SessionExpired = "Tu sesión expiró. Vuelve a iniciar sesión.";
    public const string Forbidden = "No tienes permiso para esta acción.";

    // Login / password.
    public const string PasswordsDoNotMatch = "Las contraseñas no coinciden.";
    public const string CatalogsLoadFailed = "No se pudieron cargar los catálogos.";

    // Navigation menu.
    public const string NavDashboard = "Inicio";
    public const string NavDocuments = "Oficios";
    public const string NavCatalogs = "Catálogos";
    public const string NavUsers = "Usuarios";

    // Roles as shown to people.
    public const string RoleAdmin = "Administrador";
    public const string RoleCapturista = "Capturista";

    // Document list. "Todos"/"Todas" agrees with the filter's noun (sector / área).
    public const string AllMasculine = "Todos";
    public const string AllFeminine = "Todas";
    public const string PageRange = "{0:N0}–{1:N0} de {2:N0}";

    // Database status code -> what people read.
    public static string StatusName(string status) => status switch
    {
        DocumentStatus.Received => "Por turnar",
        DocumentStatus.Assigned => "Turnado",
        DocumentStatus.Closed => "Concluido",
        DocumentStatus.Cancelled => "Cancelado",
        _ => status,
    };
}
