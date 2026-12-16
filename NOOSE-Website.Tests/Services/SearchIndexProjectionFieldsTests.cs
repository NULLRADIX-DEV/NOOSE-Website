using System.Reflection;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Search;

namespace NOOSE_Website.Tests.Services;

/// <summary>Keeps <see cref="SearchIndexProjection.IndexedFields"/> in step with <see cref="SearchIndexProjection.For"/>.</summary>
public sealed class SearchIndexProjectionFieldsTests
{
    private static IEnumerable<Type> IndexedTypes()
        => SearchCatalog.Clrs(SearchTraits.SideIndexed)
            .Select(name => typeof(Program).Assembly.GetTypes().Single(t => t.Name == name && t.Namespace!.StartsWith("NOOSE_Website.Data.Entities")))
            .Append(typeof(NOOSE_Website.Data.Entities.People.PersonAlias));

    private static string Fingerprint(object entity)
    {
        var row = SearchIndexProjection.For(entity)!.Value;
        return string.Join("|", row.EntityType, row.EntityId, row.SourceId,
            string.Join(",", row.PhoneticKeys), string.Join(",", row.Stems));
    }

    private static object Build(Type type)
    {
        var entity = Activator.CreateInstance(type)!;
        foreach (var property in StringProperties(type))
        {
            property.SetValue(entity, "Baseline");
        }
        return entity;
    }

    private static IEnumerable<PropertyInfo> StringProperties(Type type)
        => type.GetProperties().Where(p => p.PropertyType == typeof(string) && p.CanWrite
            && p.GetIndexParameters().Length == 0 && p.Name != "Id");

    [Fact]
    public void Indexed_fields_match_the_projection()
    {
        foreach (var type in IndexedTypes())
        {
            var fields = SearchIndexProjection.IndexedFields(type);
            Assert.NotNull(fields);
            foreach (var property in StringProperties(type))
            {
                var entity = Build(type);
                var before = Fingerprint(entity);
                property.SetValue(entity, "Zulumango Quarkfeld");
                var changes = before != Fingerprint(entity);

                Assert.True(changes == fields!.Contains(property.Name),
                    $"{type.Name}.{property.Name}: projection changes={changes}, listed={fields.Contains(property.Name)}");
            }
        }
    }

    [Fact]
    public void Every_listed_field_exists_on_its_type()
    {
        foreach (var type in IndexedTypes())
        {
            foreach (var name in SearchIndexProjection.IndexedFields(type)!)
            {
                Assert.NotNull(type.GetProperty(name));
            }
        }
    }

    [Fact]
    public void A_type_outside_the_index_has_no_fields()
        => Assert.Null(SearchIndexProjection.IndexedFields(typeof(NOOSE_Website.Data.Entities.Common.Comment)));
}
