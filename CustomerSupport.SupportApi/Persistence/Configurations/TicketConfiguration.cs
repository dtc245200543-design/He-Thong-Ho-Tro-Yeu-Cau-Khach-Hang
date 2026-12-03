using CustomerSupport.SupportApi.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomerSupport.SupportApi.Persistence.Configurations;

public sealed class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.ToTable("tickets", table =>
        {
            table.HasCheckConstraint(
                "ck_tickets_status",
                "status IN ('New', 'Assigned', 'InProgress', 'Resolved')");
            table.HasCheckConstraint(
                "ck_tickets_assignment_consistent",
                "((status = 'New' AND assigned_user_id IS NULL AND assigned_group_id IS NULL) " +
                "OR (status <> 'New' AND ((assigned_user_id IS NOT NULL AND assigned_group_id IS NULL) " +
                "OR (assigned_user_id IS NULL AND assigned_group_id IS NOT NULL))))");
        });

        builder.HasKey(ticket => ticket.TicketId);

        builder.Property(ticket => ticket.TicketId)
            .HasColumnName("ticket_id")
            .ValueGeneratedOnAdd();

        builder.Property(ticket => ticket.SubmittedByUserId)
            .HasColumnName("submitted_by_user_id")
            .IsRequired();

        builder.Property(ticket => ticket.Content)
            .HasColumnName("content")
            .IsRequired();

        builder.Property(ticket => ticket.Priority)
            .HasColumnName("priority")
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(ticket => ticket.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(ticket => ticket.AssignedUserId)
            .HasColumnName("assigned_user_id");

        builder.Property(ticket => ticket.AssignedGroupId)
            .HasColumnName("assigned_group_id");

        builder.Property(ticket => ticket.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(ticket => ticket.UpdatedAt)
            .HasColumnName("updated_at")
            .IsRequired();

        builder.HasOne(ticket => ticket.SubmittedByUser)
            .WithMany(user => user.SubmittedTickets)
            .HasForeignKey(ticket => ticket.SubmittedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(ticket => ticket.AssignedUser)
            .WithMany(user => user.AssignedTickets)
            .HasForeignKey(ticket => ticket.AssignedUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(ticket => ticket.SubmittedByUserId);
        builder.HasIndex(ticket => ticket.AssignedUserId);
        builder.HasIndex(ticket => ticket.AssignedGroupId);
    }
}
