using EmlakCrm.Api.Services;
using EmlakCrm.Application.Matching;
using EmlakCrm.Contracts;
using EmlakCrm.Domain;

namespace EmlakCrm.Api.Contracts;

public static class Mapping
{
    public static NeedResponse ToResponse(this CustomerNeed n) => new(
        n.Id, n.ListingType, n.PropertyType, n.City, n.District, n.MinPrice, n.MaxPrice, n.MinRooms, n.MinArea, n.MaxArea);

    public static CustomerResponse ToResponse(this Customer c) => new(
        c.Id, c.FullName, c.Phone, c.Type, c.Status, c.Source, c.KvkkConsent, c.KvkkConsentDate, c.CreatedAt,
        c.Need?.ToResponse(), c.UserId);

    public static PropertyResponse ToResponse(this Property p) => new(
        p.Id, p.Title, p.ListingType, p.PropertyType, p.City, p.District, p.Address, p.Price, p.Rooms, p.Area,
        p.Description, p.Status, p.OwnerCustomerId, p.CreatedAt,
        p.UserId, p.EidsStatus, p.AuthorizationEndDate, p.HasWrittenContract, p.CanShare(Clock.TodayInIstanbul()));

    /// <summary>EİDS kuralı: satılık portföyün linki ancak malik onayı ve süresi geçmemiş yetkiyle paylaşılır.</summary>
    public static bool CanShare(this Property p, DateOnly today) =>
        p.ListingType != ListingType.Sale
        || (p.EidsStatus == EidsStatus.Approved && (p.AuthorizationEndDate is null || p.AuthorizationEndDate >= today));

    public static FollowUpResponse ToResponse(this FollowUp f) => new(
        f.Id, f.CustomerId, f.Customer!.FullName, f.DueDate, f.Text, f.IsDone);

    public static MatchResponse ToResponse(this Match m) => new(
        m.Id, m.Score, m.IsSeen,
        m.CustomerNeed!.Customer!.Id, m.CustomerNeed.Customer.FullName, m.CustomerNeed.Customer.Phone,
        m.Property!.Id, m.Property.Title, m.Property.Price, m.Property.District,
        MatchScorer.Explain(m.CustomerNeed, m.Property).Select(r => new MatchReasonResponse(r.IsPositive, r.Text)).ToList(),
        m.Property.CanShare(Clock.TodayInIstanbul()));

    public static PhotoResponse ToResponse(this PropertyPhoto p) => new(
        p.Id, $"/properties/{p.PropertyId}/photos/{p.Id}", p.ContentType, p.Size, p.SortOrder);

    public static ViewingResponse ToResponse(this Viewing v) => new(
        v.Id, v.StartAt, v.ReminderMinutes, v.Outcome, v.Note,
        v.CustomerId, v.Customer!.FullName, v.Customer.Phone,
        v.PropertyId, v.Property!.Title, v.Property.District, v.Property.Address);
}
