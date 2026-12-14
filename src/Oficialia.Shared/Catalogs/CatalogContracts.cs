using System.Collections.Generic;

namespace Oficialia.Shared.Catalogs
{
    // Names of the catalogs the API exposes. They are also the database table names
    // and the {catalog} part of the URL: /api/catalogs/sector
    public static class CatalogNames
    {
        public const string Region = "region";
        public const string Municipality = "municipality";
        public const string Sector = "sector";
        public const string RequestType = "request_type";
        public const string Program = "program";
        public const string Priority = "priority";
        public const string Recipient = "recipient";
        public const string ReceptionChannel = "reception_channel";
        public const string ReceptionType = "reception_type";
        public const string RequestKind = "request_kind";
        public const string OrganizationalUnit = "organizational_unit";
        public const string ExternalEntity = "external_entity";

        public static readonly IReadOnlyList<string> All = new[]
        {
            Region, Municipality, Sector, RequestType, Program, Priority, Recipient,
            ReceptionChannel, ReceptionType, RequestKind, OrganizationalUnit, ExternalEntity,
        };
    }

    // One option of a catalog (one row of a combo box).
    public sealed class CatalogItemDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }
    }

    // POST /api/catalogs/{catalog} and PUT /api/catalogs/{catalog}/{id} (admin only).
    public sealed class SaveCatalogItemRequest
    {
        public string Name { get; set; } = "";
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
