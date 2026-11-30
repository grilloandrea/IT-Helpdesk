using Helpdesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Helpdesk.Infrastructure.Persistence.Configurations;

public sealed class TicketAttachmentConfiguration : IEntityTypeConfiguration<TicketAttachment>
{
    public void Configure(EntityTypeBuilder<TicketAttachment> builder)
    {
        builder.ToTable("TicketAttachments");
        builder.HasKey(attachment => attachment.Id);

        builder.Property(attachment => attachment.OriginalFileName)
            .HasMaxLength(TicketAttachment.MaxFileNameLength)
            .IsRequired();
        builder.Property(attachment => attachment.ContentType).HasMaxLength(150).IsRequired();
        builder.Property(attachment => attachment.StorageKey).HasMaxLength(100).IsRequired();

        builder.HasIndex(attachment => attachment.TicketId);
        builder.HasIndex(attachment => attachment.AuthorUserId);
        builder.HasIndex(attachment => attachment.StorageKey).IsUnique();

        builder.HasOne(attachment => attachment.Ticket)
            .WithMany(ticket => ticket.Attachments)
            .HasForeignKey(attachment => attachment.TicketId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
