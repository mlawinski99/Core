using Core.Outbox.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Core.Outbox.Configurations;

public class ProcessedOutboxMessageConfiguration : IEntityTypeConfiguration<ProcessedOutboxMessage>
{
    public void Configure(EntityTypeBuilder<ProcessedOutboxMessage> builder)
    {
        builder.ToTable("ProcessedOutboxMessages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Type).IsRequired();
        builder.Property(x => x.Topic).IsRequired();
        builder.Property(x => x.Content).IsRequired();
        builder.Property(x => x.Outcome).HasConversion<string>();
    }
}