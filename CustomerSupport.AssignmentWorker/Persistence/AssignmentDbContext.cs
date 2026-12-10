using CustomerSupport.AssignmentWorker.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace CustomerSupport.AssignmentWorker.Persistence;

public sealed class AssignmentDbContext(DbContextOptions<AssignmentDbContext> options)
    : DbContext(options)
{
    public DbSet<Ticket> Tickets => Set<Ticket>();

    public DbSet<SupportGroup> SupportGroups => Set<SupportGroup>();

    public DbSet<TicketHistory> TicketHistory => Set<TicketHistory>();

    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Ticket>(builder =>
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
            builder.Property(ticket => ticket.Status)
                .HasColumnName("status")
                .HasMaxLength(32)
                .IsRequired()
                .IsConcurrencyToken();
            builder.Property(ticket => ticket.AssignedUserId)
                .HasColumnName("assigned_user_id");
            builder.Property(ticket => ticket.AssignedGroupId)
                .HasColumnName("assigned_group_id");
            builder.Property(ticket => ticket.UpdatedAt)
                .HasColumnName("updated_at")
                .IsRequired();
            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(ticket => ticket.SubmittedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(ticket => ticket.AssignedUserId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<SupportGroup>()
                .WithMany()
                .HasForeignKey(ticket => ticket.AssignedGroupId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(ticket => ticket.SubmittedByUserId);
            builder.HasIndex(ticket => ticket.AssignedUserId);
            builder.HasIndex(ticket => ticket.AssignedGroupId);
        });

        modelBuilder.Entity<User>(builder =>
        {
            builder.ToTable("users");
            builder.HasKey(user => user.UserId);
            builder.Property(user => user.UserId)
                .HasColumnName("user_id")
                .ValueGeneratedOnAdd();
        });

        modelBuilder.Entity<SupportGroup>(builder =>
        {
            builder.ToTable("support_groups");
            builder.HasKey(group => group.SupportGroupId);
            builder.Property(group => group.SupportGroupId)
                .HasColumnName("support_group_id")
                .ValueGeneratedOnAdd();
            builder.Property(group => group.Name)
                .HasColumnName("name")
                .IsRequired();
        });

        modelBuilder.Entity<TicketHistory>(builder =>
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
                .HasMaxLength(32);
            builder.Property(history => history.NewStatus)
                .HasColumnName("new_status")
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
            builder.HasOne<Ticket>()
                .WithMany()
                .HasForeignKey(history => history.TicketId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(history => history.ChangedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(history => new { history.TicketId, history.ChangedAt });
        });
    }
}
