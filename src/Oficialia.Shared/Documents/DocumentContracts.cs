using System;
using System.Collections.Generic;

namespace Oficialia.Shared.Documents
{
    // Values of document.status (CHECK constraint in V001).
    public static class DocumentStatus
    {
        public const string Received = "received";    // registered, not assigned yet
        public const string Assigned = "assigned";    // assigned ("turnado") to at least one area
        public const string Closed = "closed";
        public const string Cancelled = "cancelled";

        // Value accepted by POST /api/documents/{id}/status to reopen a closed or
        // cancelled document (status goes back to received/assigned automatically).
        public const string Open = "open";
    }

    // Values of document_file.kind.
    public static class FileKind
    {
        public const string Scan = "scan";                     // the oficio itself
        public const string Acknowledgment = "acknowledgment"; // stamped receipt ("acuse")
    }

    // One row of the document list (GET /api/documents). Only what the grid shows.
    public sealed class DocumentListItemDto
    {
        public long Id { get; set; }
        public int Year { get; set; }
        public int? TurnNumber { get; set; }
        public string? Folio { get; set; }
        public DateTimeOffset? ReceivedAt { get; set; }
        public string? DocumentNumber { get; set; }
        public string? SenderName { get; set; }
        public string? ExternalEntityName { get; set; }
        public string? Summary { get; set; }
        public string? Units { get; set; }   // assigned areas, comma separated
        public string Status { get; set; } = "";
        public int? PriorityId { get; set; }
        public bool NeedsReview { get; set; }
    }

    // Everything about one document (GET /api/documents/{id}).
    public sealed class DocumentDto
    {
        public long Id { get; set; }
        public int Year { get; set; }
        public int? TurnNumber { get; set; }
        public string? Folio { get; set; }
        public string? DocumentNumber { get; set; }
        public DateTime? DocumentDate { get; set; }   // date only, no time
        public DateTimeOffset? ReceivedAt { get; set; }
        public DateTimeOffset? AssignedAt { get; set; }
        public string? Summary { get; set; }
        public string? AdditionalInfo { get; set; }
        public SenderDto? Sender { get; set; }
        public int? RecipientId { get; set; }
        public int? PriorityId { get; set; }
        public int? RegionId { get; set; }
        public int? MunicipalityId { get; set; }
        public string? Locality { get; set; }
        public int? SectorId { get; set; }
        public int? RequestTypeId { get; set; }
        public string? RequestTypeDetail { get; set; }
        public int? RequestKindId { get; set; }
        public int? ReceptionChannelId { get; set; }
        public int? ReceptionTypeId { get; set; }
        public int? AnnexPages { get; set; }
        public string? AnnexNote { get; set; }
        public string Status { get; set; } = "";
        public bool NeedsReview { get; set; }
        public string? ReviewNote { get; set; }
        public string? LegacyFolio { get; set; }
        public List<AssignmentDto> Assignments { get; set; } = new List<AssignmentDto>();
        public List<DocumentFileDto> Files { get; set; } = new List<DocumentFileDto>();
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset UpdatedAt { get; set; }
    }

    public sealed class SenderDto
    {
        public long Id { get; set; }
        public string? PaternalSurname { get; set; }
        public string? MaternalSurname { get; set; }
        public string? FirstName { get; set; }
        public string? Position { get; set; }
        public string? Area { get; set; }
        public string? Phone { get; set; }
        public int? ExternalEntityId { get; set; }
        public string? ExternalEntityName { get; set; }
    }

    public sealed class AssignmentDto
    {
        public long Id { get; set; }
        public int OrganizationalUnitId { get; set; }
        public string OrganizationalUnitName { get; set; } = "";
        public string? Instruction { get; set; }
        public DateTimeOffset AssignedAt { get; set; }
    }

    public sealed class DocumentFileDto
    {
        public long Id { get; set; }
        public string Kind { get; set; } = "";
        public string? OriginalName { get; set; }
        public long? SizeBytes { get; set; }
        public bool IsReachable { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
    }

    // Body of POST /api/documents (create) and PUT /api/documents/{id} (edit).
    // Turn number and folio are NOT here: the API generates them on create.
    public sealed class SaveDocumentRequest
    {
        public string? DocumentNumber { get; set; }
        public DateTime? DocumentDate { get; set; }
        public DateTimeOffset? ReceivedAt { get; set; }
        public string? Summary { get; set; }
        public string? AdditionalInfo { get; set; }
        public SenderInput Sender { get; set; } = new SenderInput();
        public int? RecipientId { get; set; }
        public int? PriorityId { get; set; }
        public int? RegionId { get; set; }
        public int? MunicipalityId { get; set; }
        public string? Locality { get; set; }
        public int? SectorId { get; set; }
        public int? RequestTypeId { get; set; }
        public string? RequestTypeDetail { get; set; }
        public int? RequestKindId { get; set; }
        public int? ReceptionChannelId { get; set; }
        public int? ReceptionTypeId { get; set; }
        public int? AnnexPages { get; set; }
        public string? AnnexNote { get; set; }
        public List<AssignmentInput> Assignments { get; set; } = new List<AssignmentInput>();

        // true = a person checked this (migrated) document: clears its "needs review" flag.
        // Editing without it keeps the flag as it was.
        public bool MarkReviewed { get; set; }
    }

    // Sender of a document being saved. With Id: an existing sender (picked from the
    // search) whose data is updated with these values. Without Id: a new sender.
    public sealed class SenderInput
    {
        public long? Id { get; set; }
        public string? PaternalSurname { get; set; }
        public string? MaternalSurname { get; set; }
        public string? FirstName { get; set; }
        public string? Position { get; set; }
        public string? Area { get; set; }
        public string? Phone { get; set; }
        public int? ExternalEntityId { get; set; }
    }

    public sealed class AssignmentInput
    {
        public int OrganizationalUnitId { get; set; }
        public string? Instruction { get; set; }
    }

    // Body of POST /api/documents/{id}/status: "closed", "cancelled" or "open".
    public sealed class ChangeStatusRequest
    {
        public string Status { get; set; } = "";
    }

    // Query string of GET /api/documents. Every filter is optional.
    // Dates are calendar days in Mexico City time; To includes the whole day.
    public sealed class DocumentQuery
    {
        public string? Search { get; set; }      // folio, number, summary, sender, entity
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public int? Year { get; set; }
        public int? OrganizationalUnitId { get; set; }
        public int? SectorId { get; set; }
        public int? MunicipalityId { get; set; }
        public int? PriorityId { get; set; }
        public string? Status { get; set; }
        public bool? NeedsReview { get; set; }
        public string? SortBy { get; set; }      // receivedAt (default), folio, documentDate
        // Optional (nullable) so the query string may omit them; defaults: newest first,
        // page 1, 50 per page (max 100).
        public bool? SortDescending { get; set; }
        public int? Page { get; set; }
        public int? PageSize { get; set; }
    }

    // A page of results plus the total, so the client can show "1–50 de 1,427".
    public sealed class PagedResult<T>
    {
        public List<T> Items { get; set; } = new List<T>();
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalCount { get; set; }
    }
}
