using CustomerSupport.SupportApi.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomerSupport.SupportApi.Persistence.Configurations;

public sealed class TicketHistoryConfiguration : IEntityTypeConfiguration<TicketHistory>
{
    public void Configure(EntityTypeBuilder<TicketHistory> builder)
    {
        builder.ToTable("ticket_history");
        builder.HasKey(history => history.TicketHistoryId);

        builder.Property(history => history.TicketHistoryId)
            .HasColumnName("ticket_history_id")
            .ValueGeneratedOnAdd();

        builder.Property(history => history.TicketId)
            .HasColumnName("ticket_id")
            .IsRequired();

        builder.Property(history => history.ChangedByUserId)
            .HasColumnName("changed_by_user_id");

        builder.Property(history => history.ChangeType)
            .HasColumnName("change_type")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(history => history.OldStatus)
            .HasColumnName("old_status")
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(history => history.NewStatus)
            .HasColumnName("new_status")
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(history => history.OldAssignedUserId)
            .HasColumnName("old_assigned_user_id");

        builder.Property(history => history.NewAssignedUserId)
            .HasColumnName("new_assigned_user_id");

        builder.Property(history => history.OldAssignedGroupId)
            .HasColumnName("old_assigned_group_id");

        builder.Property(history => history.NewAssignedGroupId)
            .HasColumnName("new_assigned_group_id");

        builder.Property(history => history.ChangedAt)
            .HasColumnName("changed_at")
            .IsRequired();

        builder.HasOne(history => history.Ticket)
            .WithMany(ticket => ticket.History)
            .HasForeignKey(history => history.TicketId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(history => history.ChangedByUser)
            .WithMany(user => user.TicketChanges)
            .HasForeignKey(history => history.ChangedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(history => new { history.TicketId, history.ChangedAt });
    }
}
