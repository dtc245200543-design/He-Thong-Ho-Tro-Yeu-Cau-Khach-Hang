using CustomerSupport.SupportApi.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomerSupport.SupportApi.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.HasKey(user => user.UserId);
        builder.Property(user => user.UserId)
            .HasColumnName("user_id")
            .ValueGeneratedOnAdd();
        builder.Property(user => user.Email)
            .HasColumnName("email")
            .HasMaxLength(254);
        builder.Property(user => user.PasswordHash)
            .HasColumnName("password_hash");
        builder.HasIndex(user => user.Email)
            .IsUnique()
            .HasFilter("email IS NOT NULL");
    }
}
