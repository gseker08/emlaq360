using System.ComponentModel.DataAnnotations;
using EmlakCrm.Domain;

namespace EmlakCrm.Contracts;

public record RegisterRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(8), MaxLength(100)] string Password,
    [Required, MaxLength(200)] string FullName,
    [MaxLength(30)] string? Phone,
    // Davet koduyla kayıt olan danışman o ofise katılır; kod yoksa yeni ofis kurulur ve kullanıcı yöneticisi olur.
    [MaxLength(200)] string? OfficeName = null,
    [MaxLength(16)] string? InviteCode = null);

public record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

public record AuthResponse(
    string Token, DateTime ExpiresAt, Guid UserId, string FullName,
    Guid OfficeId, string OfficeName, UserRole Role);

public record CustomerRequest(
    [Required, MaxLength(200)] string FullName,
    [Required, MaxLength(30)] string Phone,
    [EnumDataType(typeof(CustomerType))] CustomerType Type,
    [EnumDataType(typeof(CustomerStatus))] CustomerStatus Status,
    [MaxLength(100)] string? Source,
    bool KvkkConsent);

public record CustomerResponse(
    Guid Id, string FullName, string Phone, CustomerType Type, CustomerStatus Status,
    string? Source, bool KvkkConsent, DateTime? KvkkConsentDate, DateTime CreatedAt, NeedResponse? Need,
    Guid? AssignedUserId);

public record NeedRequest(
    [EnumDataType(typeof(ListingType))] ListingType ListingType,
    [EnumDataType(typeof(PropertyType))] PropertyType PropertyType,
    [MaxLength(100)] string? City,
    [MaxLength(100)] string? District,
    [Range(0, double.MaxValue)] decimal? MinPrice,
    [Range(0, double.MaxValue)] decimal? MaxPrice,
    [Range(0, 50)] int? MinRooms,
    [Range(0, 1000000)] int? MinArea,
    [Range(0, 1000000)] int? MaxArea);

public record NeedResponse(
    Guid Id, ListingType ListingType, PropertyType PropertyType, string? City, string? District,
    decimal? MinPrice, decimal? MaxPrice, int? MinRooms, int? MinArea, int? MaxArea);

public record NoteRequest([Required, MaxLength(4000)] string Text);
public record NoteResponse(Guid Id, string Text, DateTime CreatedAt);

public record FollowUpRequest(DateTimeOffset DueDate, [Required, MaxLength(1000)] string Text);
public record FollowUpResponse(Guid Id, Guid CustomerId, string CustomerName, DateTime DueDate, string Text, bool IsDone);

public record PropertyRequest(
    [Required, MaxLength(200)] string Title,
    [EnumDataType(typeof(ListingType))] ListingType ListingType,
    [EnumDataType(typeof(PropertyType))] PropertyType PropertyType,
    [Required, MaxLength(100)] string City,
    [Required, MaxLength(100)] string District,
    [MaxLength(500)] string? Address,
    [Range(0, double.MaxValue)] decimal Price,
    [Range(0, 50)] int Rooms,
    [Range(0, 1000000)] int Area,
    [MaxLength(4000)] string? Description,
    [EnumDataType(typeof(PropertyStatus))] PropertyStatus Status,
    Guid? OwnerCustomerId,
    [EnumDataType(typeof(EidsStatus))] EidsStatus EidsStatus = EidsStatus.None,
    DateOnly? AuthorizationEndDate = null,
    bool HasWrittenContract = false);

public record PropertyResponse(
    Guid Id, string Title, ListingType ListingType, PropertyType PropertyType, string City, string District,
    string? Address, decimal Price, int Rooms, int Area, string? Description, PropertyStatus Status,
    Guid? OwnerCustomerId, DateTime CreatedAt,
    Guid UserId, EidsStatus EidsStatus, DateOnly? AuthorizationEndDate, bool HasWrittenContract,
    // Satılık portföy EİDS onayı ve süresi geçmemiş yetki olmadan paylaşılamaz; kiralıkta bu koşul aranmaz.
    bool CanShare);

public record MatchResponse(
    Guid Id, int Score, bool IsSeen,
    Guid CustomerId, string CustomerName, string CustomerPhone,
    Guid PropertyId, string PropertyTitle, decimal PropertyPrice, string PropertyDistrict,
    List<MatchReasonResponse> Reasons, bool PropertyCanShare);

/// <summary>Puanın gerekçesi. <c>IsPositive</c> false ise talepten sapmadır (ör. "Bütçenin %9 üstünde").</summary>
public record MatchReasonResponse(bool IsPositive, string Text);

public record PhotoResponse(Guid Id, string Url, string ContentType, long Size, int SortOrder);

public record PhotoOrderRequest([Required, MinLength(1)] List<Guid> PhotoIds);

public record ViewingRequest(
    Guid CustomerId,
    Guid PropertyId,
    DateTimeOffset StartAt,
    [Range(0, 10080)] int? ReminderMinutes,
    [MaxLength(4000)] string? Note);

public record ViewingOutcomeRequest(
    [EnumDataType(typeof(ViewingOutcome))] ViewingOutcome Outcome,
    [MaxLength(4000)] string? Note);

public record ViewingResponse(
    Guid Id, DateTime StartAt, int? ReminderMinutes, ViewingOutcome Outcome, string? Note,
    Guid CustomerId, string CustomerName, string CustomerPhone,
    Guid PropertyId, string PropertyTitle, string PropertyDistrict, string? PropertyAddress);

public record TodayResponse(
    List<FollowUpResponse> OverdueFollowUps, List<FollowUpResponse> TodayFollowUps,
    List<ViewingResponse> TodayViewings, List<MatchResponse> NewMatches,
    List<ExpiringAuthorizationResponse> ExpiringAuthorizations,
    List<TodayActionResponse> Actions);

public record ExpiringAuthorizationResponse(
    Guid PropertyId, string PropertyTitle, DateOnly AuthorizationEndDate, int DaysLeft,
    Guid? OwnerCustomerId, string? OwnerName, string? OwnerPhone);

public enum TodayActionKind { NewMatches = 1, OverdueFollowUp = 2, AuthorizationExpiring = 3 }

/// <summary>"Kimi aramalı, neden" listesinin bir satırı: aranacak kişi ve arama nedeni.</summary>
public record TodayActionResponse(
    TodayActionKind Kind, string Reason, string Title, string? Detail,
    Guid? CustomerId, string? Phone, Guid? PropertyId);

// ---- Ofis yönetimi

public record OfficeResponse(Guid Id, string Name, List<MemberResponse> Members);

/// <summary>Sayılar yalnızca yöneticiye dolu döner.</summary>
public record MemberResponse(
    Guid Id, string FullName, string Email, UserRole Role,
    int? PropertyCount, int? CustomerCount, int? OverdueFollowUpCount);

public record InvitationRequest([Required, EmailAddress, MaxLength(256)] string Email);

public record InvitationResponse(Guid Id, string Email, string Code, DateTime CreatedAt, DateTime? AcceptedAt);

/// <summary><c>UserId</c> boşsa müşteriler atanmamışa döner.</summary>
public record AssignmentRequest([Required, MinLength(1), MaxLength(200)] List<Guid> CustomerIds, Guid? UserId);

public record OfficeDashboardResponse(
    int ActiveProperties, int ActiveCustomers, int Viewings, int UnassignedCustomers,
    int OverdueFollowUps, int ExpiringAuthorizations, List<AgentPerformanceResponse> Agents);

public record AgentPerformanceResponse(
    Guid UserId, string FullName, int Viewings, int LikedViewings, int NewCustomers, int OverdueFollowUps, int Closings);

public record PerformanceResponse(DateTime From, DateTime To, List<AgentPerformanceResponse> Agents);
