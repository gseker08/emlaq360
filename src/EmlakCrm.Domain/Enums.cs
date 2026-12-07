namespace EmlakCrm.Domain;

public enum ListingType { Sale = 1, Rent = 2 }

public enum PropertyType { Apartment = 1, House = 2, Land = 3, Commercial = 4 }

/// <summary>Müşterinin rolü: alıcı, kiracı, satıcı veya ev sahibi.</summary>
public enum CustomerType { Buyer = 1, Tenant = 2, Seller = 3, Landlord = 4 }

public enum CustomerStatus { Active = 1, Passive = 2, Closed = 3 }

public enum PropertyStatus { Active = 1, Reserved = 2, Sold = 3, Rented = 4, Passive = 5 }

/// <summary>Gösterim sonrası müşterinin tepkisi.</summary>
public enum ViewingOutcome { Pending = 0, Liked = 1, Maybe = 2, Disliked = 3, Cancelled = 4 }
