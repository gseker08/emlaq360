using System.ComponentModel.DataAnnotations;
using EmlakCrm.Domain;

namespace EmlakCrm.Api.Contracts;

public record RegisterRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(8), MaxLength(100)] string Password,
    [Required, MaxLength(200)] string FullName,
    [MaxLength(30)] string? Phone);

public record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

public record AuthResponse(string Token, DateTime ExpiresAt, Guid UserId, string FullName);

public record CustomerRequest(
    [Required, MaxLength(200)] string FullName,
    [Required, MaxLength(30)] string Phone,
    [EnumDataType(typeof(CustomerType))] CustomerType Type,
    [EnumDataType(typeof(CustomerStatus))] CustomerStatus Status,
    [MaxLength(100)] string? Source,
    bool KvkkConsent);

public record CustomerResponse(
    Guid Id, string FullName, string Phone, CustomerType Type, CustomerStatus Status,
    string? Source, bool KvkkConsent, DateTime? KvkkConsentDate, DateTime CreatedAt, NeedResponse? Need);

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
    Guid? OwnerCustomerId);

public record PropertyResponse(
    Guid Id, string Title, ListingType ListingType, PropertyType PropertyType, string City, string District,
    string? Address, decimal Price, int Rooms, int Area, string? Description, PropertyStatus Status,
    Guid? OwnerCustomerId, DateTime CreatedAt);

public record MatchResponse(
    Guid Id, int Score, bool IsSeen,
    Guid CustomerId, string CustomerName, string CustomerPhone,
    Guid PropertyId, string PropertyTitle, decimal PropertyPrice, string PropertyDistrict);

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
    List<ViewingResponse> TodayViewings, List<MatchResponse> NewMatches);
