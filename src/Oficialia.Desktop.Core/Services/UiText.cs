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

    public const string DarkMode = "Modo oscuro";
    public const string LightMode = "Modo claro";

    // Automatic updates.
    public const string VersionLabel = "Versión {0}";
    public const string UpdateReady = "La versión {0} está lista. Se instalará sola la próxima vez que abras el programa, o ahora si reinicias.";
    public const string WhatsNewTitle = "Novedades de la versión {0}";

    // Dashboard charts.
    public const string OtherUnits = "Otras {0} áreas";
    public const string OtherSectors = "Otros {0} sectores";
    public const string BarDetail = "{0}: {1:N0} oficios";
    public const string BarDetailOne = "{0}: 1 oficio";

    // Administration.
    public const string NewItem = "Nuevo elemento";
    public const string EditItem = "Editar elemento";
    public const string NewUser = "Nuevo usuario";
    public const string EditUser = "Editar usuario";
    public const string TemporaryPassword = "Contraseña temporal (mínimo 8 caracteres)";
    public const string NewTemporaryPassword = "Nueva contraseña temporal (vacío = no cambiarla)";
    public const string ItemSaved = "Se guardó «{0}».";
    public const string Active = "Activo";
    public const string Inactive = "Inactivo";
    public const string Never = "Nunca";

    // Document list. "Todos"/"Todas" agrees with the filter's noun (sector / área).
    public const string AllMasculine = "Todos";
    public const string AllFeminine = "Todas";
    public const string PageRange = "{0:N0}–{1:N0} de {2:N0}";

    // Next to the spinner, while waiting.
    public const string Loading = "Cargando…";
    public const string Saving = "Guardando…";
    public const string UploadingPdf = "Subiendo PDF…";
    public const string OpeningPdf = "Abriendo PDF…";

    // Document form.
    public const string NewDocument = "Nuevo oficio";
    public const string EditDocument = "Oficio {0}";
    public const string NoFolio = "sin folio";
    public const string NoSelection = "(Sin especificar)";
    public const string AddUnit = "Agregar área…";
    public const string OnlyNumbers = "Escribe solo números.";
    public const string DocumentCreated = "Oficio registrado con el folio {0}.";
    public const string ChangesSaved = "Cambios guardados.";
    public const string NeedsReview = "Este oficio necesita revisión.";
    public const string SaveFirst = "Guarda los cambios antes de cambiar el estado.";
    public const string ConfirmDiscard = "Hay cambios sin guardar. ¿Quieres salir y perderlos?";
    public const string ConfirmFinish = "¿Marcar este oficio como concluido?";
    public const string ConfirmCancel = "¿Cancelar este oficio? Conservará su folio y podrás reabrirlo.";
    public const string ConfirmReopen = "¿Reabrir este oficio?";
    public const string ConfirmRemoveFile = "¿Quitar «{0}» de este oficio?";
    public const string SaveBeforeVolante = "Guarda los cambios antes de abrir el volante.";
    public const string Pages = "{0} fojas";
    public const string FileScan = "Oficio";
    public const string FileAcknowledgment = "Acuse firmado";
    public const string FilePending = "Se subirá al guardar";
    public const string FileUnreachable = "No disponible en el servidor";
    public const string FileUnnamed = "Documento.pdf";
    public const string FileUnreadable = "No se pudo abrir el archivo PDF. Revisa que exista y no esté en uso.";

    // Joins the parts that have text: ("Ana", null, "Ruiz") -> "Ana Ruiz".
    public static string Join(string separator, params string?[] parts) =>
        string.Join(separator, parts.Where(p => !string.IsNullOrWhiteSpace(p)));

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
