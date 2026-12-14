using System;
using System.Collections.Generic;
using System.Linq;
using Oficialia.Shared.Auth;
using Oficialia.Shared.Catalogs;
using Oficialia.Shared.Documents;
using Oficialia.Shared.Users;

namespace Oficialia.Shared.Validation
{
    // Validation rules written ONCE and used twice: the desktop client checks a form
    // before sending it (instant feedback), and the API checks again (never trust the
    // client). Result: field name -> error messages in Spanish (shown to the user).
    // An empty result means "valid".
    public static class Validator
    {
        public const int MinPasswordLength = 8;
        public const int MaxNameLength = 200;

        public static Dictionary<string, string[]> Validate(LoginRequest r) => Errors(
            Required(nameof(r.Username), r.Username, "el usuario"),
            Required(nameof(r.Password), r.Password, "la contraseña"));

        public static Dictionary<string, string[]> Validate(ChangePasswordRequest r) => Errors(
            Required(nameof(r.CurrentPassword), r.CurrentPassword, "la contraseña actual"),
            Password(nameof(r.NewPassword), r.NewPassword),
            r.NewPassword == r.CurrentPassword
                ? (nameof(r.NewPassword), "La nueva contraseña debe ser distinta de la actual.")
                : Ok);

        public static Dictionary<string, string[]> Validate(CreateUserRequest r) => Errors(
            Required(nameof(r.Username), r.Username, "el usuario"),
            Username(nameof(r.Username), r.Username),
            Required(nameof(r.FullName), r.FullName, "el nombre completo"),
            Role(nameof(r.Role), r.Role),
            Password(nameof(r.TemporaryPassword), r.TemporaryPassword));

        public static Dictionary<string, string[]> Validate(UpdateUserRequest r) => Errors(
            Required(nameof(r.FullName), r.FullName, "el nombre completo"),
            Role(nameof(r.Role), r.Role));

        public static Dictionary<string, string[]> Validate(ResetPasswordRequest r) => Errors(
            Password(nameof(r.TemporaryPassword), r.TemporaryPassword));

        public static Dictionary<string, string[]> Validate(SaveCatalogItemRequest r) => Errors(
            Required(nameof(r.Name), r.Name, "el nombre"),
            MaxLength(nameof(r.Name), r.Name, MaxNameLength),
            r.SortOrder < 0 ? (nameof(r.SortOrder), "El orden no puede ser negativo.") : Ok);

        public const int MaxTextLength = 4000;
        public const int MaxAssignments = 20;

        public static Dictionary<string, string[]> Validate(SaveDocumentRequest r)
        {
            var s = r.Sender ?? new SenderInput();
            var unitIds = (r.Assignments ?? new List<AssignmentInput>()).Select(a => a.OrganizationalUnitId).ToList();
            return Errors(
                r.ReceivedAt == null ? (nameof(r.ReceivedAt), "Indica la fecha de recepción.") : Ok,
                Required(nameof(r.Summary), r.Summary, "el resumen del asunto"),
                MaxLength(nameof(r.Summary), r.Summary, MaxTextLength),
                MaxLength(nameof(r.AdditionalInfo), r.AdditionalInfo, MaxTextLength),
                MaxLength(nameof(r.DocumentNumber), r.DocumentNumber, MaxNameLength),
                MaxLength(nameof(r.Locality), r.Locality, MaxNameLength),
                MaxLength(nameof(r.RequestTypeDetail), r.RequestTypeDetail, MaxNameLength),
                MaxLength(nameof(r.AnnexNote), r.AnnexNote, MaxNameLength),
                s.Id == null && string.IsNullOrWhiteSpace(s.FirstName) && string.IsNullOrWhiteSpace(s.PaternalSurname)
                    ? (nameof(r.Sender), "Escribe el nombre del remitente o elige uno existente.")
                    : Ok,
                r.AnnexPages < 0 ? (nameof(r.AnnexPages), "Las fojas no pueden ser negativas.") : Ok,
                unitIds.Count != unitIds.Distinct().Count()
                    ? (nameof(r.Assignments), "Un área aparece más de una vez.")
                    : Ok,
                unitIds.Count > MaxAssignments
                    ? (nameof(r.Assignments), "Máximo " + MaxAssignments + " áreas por oficio.")
                    : Ok);
        }

        public static Dictionary<string, string[]> Validate(ChangeStatusRequest r) => Errors(
            r.Status != DocumentStatus.Closed && r.Status != DocumentStatus.Cancelled && r.Status != DocumentStatus.Open
                ? (nameof(r.Status), "Estado no válido.")
                : Ok);

        // ---- building blocks ----

        // "No error" marker. A rule returns either Ok or (field, message).
        private static readonly (string Field, string Message) Ok = ("", "");

        private static (string, string) Required(string field, string? value, string what) =>
            string.IsNullOrWhiteSpace(value) ? (field, "Escribe " + what + ".") : Ok;

        private static (string, string) MaxLength(string field, string? value, int max) =>
            value != null && value.Trim().Length > max ? (field, "Máximo " + max + " caracteres.") : Ok;

        private static (string, string) Password(string field, string? value) =>
            value == null || value.Length < MinPasswordLength
                ? (field, "La contraseña debe tener al menos " + MinPasswordLength + " caracteres.")
                : Ok;

        private static (string, string) Username(string field, string? value) =>
            !string.IsNullOrWhiteSpace(value) && !value!.All(c => char.IsLetterOrDigit(c) || c == '.' || c == '_')
                ? (field, "El usuario solo puede tener letras, números, punto y guion bajo.")
                : Ok;

        private static (string, string) Role(string field, string? value) =>
            value != Roles.Admin && value != Roles.Capturista ? (field, "Elige un rol válido.") : Ok;

        // Groups the failed rules by field.
        private static Dictionary<string, string[]> Errors(params (string Field, string Message)[] results) =>
            results
                .Where(r => r.Field.Length > 0)
                .GroupBy(r => r.Field)
                .ToDictionary(g => g.Key, g => g.Select(r => r.Message).ToArray(), StringComparer.Ordinal);
    }
}
