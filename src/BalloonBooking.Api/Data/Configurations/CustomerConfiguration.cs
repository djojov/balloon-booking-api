using BalloonBooking.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BalloonBooking.Api.Data.Configurations;

public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable(t =>
            // Emails are lowercased by the app; the database refuses anything else,
            // so the unique index can't be bypassed with different casing.
            t.HasCheckConstraint("ck_customers_email_lowercase", "email = lower(email)"));

        builder.Property(c => c.FirstName).HasMaxLength(100);
        builder.Property(c => c.LastName).HasMaxLength(100);
        builder.Property(c => c.Email).HasMaxLength(254);
        builder.Property(c => c.PhoneNumber).HasMaxLength(32);

        builder.HasIndex(c => c.Email).IsUnique();
    }
}
