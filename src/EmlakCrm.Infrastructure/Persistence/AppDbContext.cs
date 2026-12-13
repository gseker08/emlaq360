using EmlakCrm.Domain;
using Microsoft.EntityFrameworkCore;

namespace EmlakCrm.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Office> Offices => Set<Office>();
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerNeed> CustomerNeeds => Set<CustomerNeed>();
    public DbSet<Property> Properties => Set<Property>();
    public DbSet<PropertyPriceHistory> PropertyPriceHistory => Set<PropertyPriceHistory>();
    public DbSet<Note> Notes => Set<Note>();
    public DbSet<FollowUp> FollowUps => Set<FollowUp>();
    public DbSet<Match> Matches => Set<Match>();
    public DbSet<PropertyPhoto> PropertyPhotos => Set<PropertyPhoto>();
    public DbSet<Viewing> Viewings => Set<Viewing>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Office>().Property(x => x.Name).HasMaxLength(200);

        b.Entity<Invitation>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Email).HasMaxLength(256);
            e.Property(x => x.Code).HasMaxLength(16);
            e.HasOne<Office>().WithMany().HasForeignKey(x => x.OfficeId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<User>(e =>
        {
            e.HasOne<Office>().WithMany().HasForeignKey(x => x.OfficeId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Email).HasMaxLength(256);
            e.Property(x => x.FullName).HasMaxLength(200);
        });

        b.Entity<Customer>(e =>
        {
            e.HasIndex(x => x.UserId);
            e.HasIndex(x => x.OfficeId);
            e.Property(x => x.FullName).HasMaxLength(200);
            e.Property(x => x.Phone).HasMaxLength(30);
            e.HasOne<Office>().WithMany().HasForeignKey(x => x.OfficeId).OnDelete(DeleteBehavior.Cascade);
            // Danışman silinirse müşterileri ofiste kalır ve atanmayı bekler.
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Need).WithOne(x => x.Customer!)
                .HasForeignKey<CustomerNeed>(x => x.CustomerId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Notes).WithOne().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.FollowUps).WithOne(x => x.Customer!)
                .HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<CustomerNeed>(e =>
        {
            e.Property(x => x.MinPrice).HasPrecision(18, 2);
            e.Property(x => x.MaxPrice).HasPrecision(18, 2);
        });

        b.Entity<Property>(e =>
        {
            e.HasIndex(x => x.UserId);
            e.HasIndex(x => x.OfficeId);
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Price).HasPrecision(18, 2);
            e.HasOne<Office>().WithMany().HasForeignKey(x => x.OfficeId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Customer>().WithMany().HasForeignKey(x => x.OwnerCustomerId).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(x => x.PriceHistory).WithOne().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Photos).WithOne().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PropertyPriceHistory>().Property(x => x.Price).HasPrecision(18, 2);

        b.Entity<PropertyPhoto>(e =>
        {
            e.Property(x => x.StorageKey).HasMaxLength(200);
            e.Property(x => x.ContentType).HasMaxLength(50);
        });

        b.Entity<Viewing>(e =>
        {
            e.HasIndex(x => x.StartAt);
            e.Property(x => x.Note).HasMaxLength(4000);
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Property).WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Match>(e =>
        {
            e.HasIndex(x => new { x.CustomerNeedId, x.PropertyId }).IsUnique();
            e.HasOne(x => x.CustomerNeed).WithMany().HasForeignKey(x => x.CustomerNeedId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Property).WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
