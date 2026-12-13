namespace EmlakCrm.Domain;

public class Office
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Yöneticinin bir danışmanı ofise çağırdığı tek kullanımlık davet.</summary>
public class Invitation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OfficeId { get; set; }
    public string Email { get; set; } = "";
    /// <summary>Danışmanın kayıt olurken girdiği kod.</summary>
    public string Code { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? AcceptedAt { get; set; }
}

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OfficeId { get; set; }
    public UserRole Role { get; set; } = UserRole.Manager;
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Phone { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Customer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OfficeId { get; set; }
    /// <summary>Müşteriyle ilgilenen danışman. Boşsa müşteri atanmayı bekliyordur.</summary>
    public Guid? UserId { get; set; }
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public CustomerType Type { get; set; }
    public CustomerStatus Status { get; set; } = CustomerStatus.Active;
    public string? Source { get; set; }
    public bool KvkkConsent { get; set; }
    public DateTime? KvkkConsentDate { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public CustomerNeed? Need { get; set; }
    public List<Note> Notes { get; set; } = new();
    public List<FollowUp> FollowUps { get; set; } = new();
}

/// <summary>Müşterinin aradığı mülkün profili. Boş bırakılan alan kısıt sayılmaz.</summary>
public class CustomerNeed
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public ListingType ListingType { get; set; }
    public PropertyType PropertyType { get; set; }
    public string? City { get; set; }
    public string? District { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public int? MinRooms { get; set; }
    public int? MinArea { get; set; }
    public int? MaxArea { get; set; }
}

public class Property
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OfficeId { get; set; }
    /// <summary>Portföyü ekleyen danışman.</summary>
    public Guid UserId { get; set; }
    public Guid? OwnerCustomerId { get; set; }
    public string Title { get; set; } = "";
    public ListingType ListingType { get; set; }
    public PropertyType PropertyType { get; set; }
    public string City { get; set; } = "";
    public string District { get; set; } = "";
    public string? Address { get; set; }
    public decimal Price { get; set; }
    /// <summary>Oda sayısı (salon hariç). "3+1" için 3.</summary>
    public int Rooms { get; set; }
    public int Area { get; set; }
    public string? Description { get; set; }
    public PropertyStatus Status { get; set; } = PropertyStatus.Active;
    public EidsStatus EidsStatus { get; set; } = EidsStatus.None;
    /// <summary>Malikin verdiği yetkinin son günü. Boşsa yetki süresi girilmemiştir.</summary>
    public DateOnly? AuthorizationEndDate { get; set; }
    public bool HasWrittenContract { get; set; }
    /// <summary>Portföy satıldı ya da kiralandı durumuna geçtiğinde yazılır; performans raporu bunu sayar.</summary>
    public DateTime? ClosedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<PropertyPriceHistory> PriceHistory { get; set; } = new();
    public List<PropertyPhoto> Photos { get; set; } = new();
}

public class PropertyPhoto
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PropertyId { get; set; }
    /// <summary>Depodaki anahtar. Sunucu üretir, kullanıcının dosya adı kullanılmaz.</summary>
    public string StorageKey { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long Size { get; set; }
    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class PropertyPriceHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PropertyId { get; set; }
    public decimal Price { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}

public class Note
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerId { get; set; }
    public string Text { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class FollowUp
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public DateTime DueDate { get; set; }
    public string Text { get; set; } = "";
    public bool IsDone { get; set; }
}

public class Match
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerNeedId { get; set; }
    public CustomerNeed? CustomerNeed { get; set; }
    public Guid PropertyId { get; set; }
    public Property? Property { get; set; }
    public int Score { get; set; }
    public bool IsSeen { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Viewing
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public Guid PropertyId { get; set; }
    public Property? Property { get; set; }
    public DateTime StartAt { get; set; }
    /// <summary>Randevudan kaç dakika önce hatırlatılacağı. Boşsa hatırlatma yok.</summary>
    public int? ReminderMinutes { get; set; }
    public ViewingOutcome Outcome { get; set; } = ViewingOutcome.Pending;
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
