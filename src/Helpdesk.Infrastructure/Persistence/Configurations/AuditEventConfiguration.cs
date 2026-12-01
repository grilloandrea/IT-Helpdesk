using Helpdesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Helpdesk.Infrastructure.Persistence.Configurations;

public sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> builder)
    {
        builder.ToTable("AuditEvents");
        builder.HasKey(auditEvent => auditEvent.Id);

        builder.Property(auditEvent => auditEvent.OccurredAtUtc).IsRequired();
        builder.Property(auditEvent => auditEvent.ActorEmail)
            .HasMaxLength(AuditEvent.MaxActorEmailLength);
        builder.Property(auditEvent => auditEvent.Action)
            .HasConversion<string>()
            .HasMaxLength(50)
            .IsRequired();
        builder.Property(auditEvent => auditEvent.ResourceType)
            .HasConversion<string>()
            .HasMaxLength(50)
            .IsRequired();
        builder.Property(auditEvent => auditEvent.Metadata)
            .HasMaxLength(AuditEvent.MaxMetadataLength);

        builder.HasIndex(auditEvent => auditEvent.OccurredAtUtc);
        builder.HasIndex(auditEvent => auditEvent.Action);
        builder.HasIndex(auditEvent => auditEvent.ResourceType);
        builder.HasIndex(auditEvent => auditEvent.ActorUserId);
        builder.HasIndex(auditEvent => new { auditEvent.ResourceType, auditEvent.ResourceId });
    }
}
