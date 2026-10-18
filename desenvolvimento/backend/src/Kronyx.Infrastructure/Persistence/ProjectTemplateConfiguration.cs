using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Templates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kronyx.Infrastructure.Persistence;

public class ProjectTemplateConfiguration : IEntityTypeConfiguration<ProjectTemplate>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public void Configure(EntityTypeBuilder<ProjectTemplate> builder)
    {
        builder.ToTable("project_templates");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Name).HasMaxLength(ProjectTemplate.MaxNameLength).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(ProjectTemplate.MaxDescriptionLength).IsRequired();
        builder.Property(t => t.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Version).HasMaxLength(50).IsRequired();
        builder.Property(t => t.SourceProjectName).HasMaxLength(200).IsRequired();
        builder.Property(t => t.CreatedBy).HasMaxLength(100).IsRequired();
        builder.Property(t => t.PlannedValue).HasPrecision(14, 2);
        builder.Property(t => t.ReturnValue).HasPrecision(14, 2);
        // O conteúdo é sempre lido e gravado por inteiro, então fica num único campo de texto (JSON).
        builder.Property(t => t.Content)
            .HasConversion(
                c => JsonSerializer.Serialize(c, Json),
                s => JsonSerializer.Deserialize<TemplateContent>(s, Json) ?? TemplateContent.Empty,
                new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<TemplateContent>(
                    (a, b) => ReferenceEquals(a, b), c => c.GetHashCode(), c => c))
            .HasColumnType("text").IsRequired();
        builder.HasIndex(t => t.Name);
    }
}
