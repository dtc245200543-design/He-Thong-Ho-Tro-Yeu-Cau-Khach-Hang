using CustomerSupport.SupportApi.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomerSupport.SupportApi.Persistence.Configurations;

public sealed class SupportGroupConfiguration : IEntityTypeConfiguration<SupportGroup>
{
    public void Configure(EntityTypeBuilder<SupportGroup> builder)
    {
        builder.ToTable("support_groups");
        builder.HasKey(group => group.SupportGroupId);

        builder.Property(group => group.SupportGroupId)
            .HasColumnName("support_group_id")
            .ValueGeneratedOnAdd();

        builder.Property(group => group.Name)
            .HasColumnName("name")
            .IsRequired();

        builder.HasMany(group => group.AssignedTickets)
            .WithOne(ticket => ticket.AssignedGroup)
            .HasForeignKey(ticket => ticket.AssignedGroupId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
