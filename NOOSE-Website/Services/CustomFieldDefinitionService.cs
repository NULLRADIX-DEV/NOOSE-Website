using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Common;

namespace NOOSE_Website.Services;

public class CustomFieldDefinitionService(IDbContextFactory<AppDbContext> dbFactory, RareData rare) : ICustomFieldDefinitionService
{
    public async Task<List<CustomFieldDefinition>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var all = await LoadAsync(cancellationToken);
        return all.Select(Copy).ToList();
    }

    /// <summary>Every live definition in database order; the callers filter and copy.</summary>
    private Task<List<CustomFieldDefinition>> LoadAsync(CancellationToken cancellationToken)
        => rare.GetAsync(RareData.Areas.CustomFields, async ct =>
        {
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            return await db.CustomFieldDefinitions.AsNoTracking()
                .OrderBy(d => d.EntityType).ThenBy(d => d.Order).ThenBy(d => d.Name)
                .ToListAsync(ct);
        }, cancellationToken);

    private static CustomFieldDefinition Copy(CustomFieldDefinition d) => new()
    {
        Id = d.Id,
        EntityType = d.EntityType,
        Name = d.Name,
        FieldType = d.FieldType,
        Options = d.Options,
        Mandatory = d.Mandatory,
        Order = d.Order,
        IsActive = d.IsActive,
        CreatedAt = d.CreatedAt,
        CreatedById = d.CreatedById,
        ModifiedAt = d.ModifiedAt,
        ModifiedById = d.ModifiedById,
        IsDeleted = d.IsDeleted,
        DeletedAt = d.DeletedAt,
        DeletedById = d.DeletedById,
    };

    public async Task<List<CustomFieldDefinition>> GetForTypeAsync(string entityType, bool onlyActive, CancellationToken cancellationToken = default)
    {
        // keeps database order
        var all = await LoadAsync(cancellationToken);
        return all
            .Where(d => string.Equals(d.EntityType, entityType, StringComparison.OrdinalIgnoreCase) && (!onlyActive || d.IsActive))
            .Select(Copy)
            .ToList();
    }

    public async Task<CustomFieldDefinition> CreateAsync(CustomFieldDefinitionInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireLeadership(actor);

        var (name, entityType) = Validate(input);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (await db.CustomFieldDefinitions.AnyAsync(d => d.EntityType == entityType && d.Name == name, cancellationToken))
        {
            throw new InvalidOperationException($"Für diesen Aktentyp existiert bereits ein Feld „{name}“.");
        }

        var definition = new CustomFieldDefinition { Name = name, EntityType = entityType };
        Apply(definition, input);
        db.CustomFieldDefinitions.Add(definition);
        await db.SaveChangesAsync(cancellationToken);
        rare.Retire(RareData.Areas.CustomFields);
        return definition;
    }

    public async Task RefreshAsync(string id, CustomFieldDefinitionInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireLeadership(actor);

        var (name, entityType) = Validate(input);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var definition = await db.CustomFieldDefinitions.FirstOrDefaultAsync(d => d.Id == id, cancellationToken)
            ?? throw new InvalidOperationException("Feld-Definition nicht gefunden.");
        if (await db.CustomFieldDefinitions.AnyAsync(d => d.Id != id && d.EntityType == entityType && d.Name == name, cancellationToken))
        {
            throw new InvalidOperationException($"Für diesen Aktentyp existiert bereits ein Feld „{name}“.");
        }

        definition.Name = name;
        definition.EntityType = entityType;
        Apply(definition, input);
        await db.SaveChangesAsync(cancellationToken);
        rare.Retire(RareData.Areas.CustomFields);
    }

    public async Task DeleteAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireLeadership(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var definition = await db.CustomFieldDefinitions.FirstOrDefaultAsync(d => d.Id == id, cancellationToken);
        if (definition is null)
        {
            return;
        }
        // Interceptor rewrites Remove to soft-delete; existing values stay but are filtered out as inactive.
        db.CustomFieldDefinitions.Remove(definition);
        await db.SaveChangesAsync(cancellationToken);
        rare.Retire(RareData.Areas.CustomFields);
    }

    private static (string Name, string EntityType) Validate(CustomFieldDefinitionInput input)
    {
        var name = (input.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidOperationException("Der Feld-Name darf nicht leer sein.");
        }
        var entityType = (input.EntityType ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(entityType))
        {
            throw new InvalidOperationException("Es muss ein Aktentyp gewählt werden.");
        }
        if (input.FieldType == CustomFieldType.Selection && string.IsNullOrWhiteSpace(input.Options))
        {
            throw new InvalidOperationException("Für ein Auswahl-Feld muss mindestens eine Option angegeben werden.");
        }
        return (name, entityType);
    }

    /// <summary>Copies the editable fields; name and entity type are validated/set beforehand.</summary>
    private static void Apply(CustomFieldDefinition definition, CustomFieldDefinitionInput input)
    {
        definition.FieldType = input.FieldType;
        definition.Options = input.FieldType == CustomFieldType.Selection ? input.Options.TrimToNull() : null;
        definition.Mandatory = input.Mandatory;
        definition.Order = input.Order;
        definition.IsActive = input.IsActive;
    }
}
