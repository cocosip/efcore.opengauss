using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class JsonTests
    {
        [Fact]
        public void Json_and_jsonb_scalar_mappings_are_available()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var source = context.GetService<IRelationalTypeMappingSource>();

            var structural = source.FindMapping(typeof(JsonElement));
            Assert.NotNull(structural);
            Assert.Equal("jsonb", structural!.StoreType);
            Assert.Equal("json", source.FindMapping(typeof(JsonElement), "json")!.StoreType);

            var stringMapping = source.FindMapping(typeof(string), "jsonb");
            Assert.NotNull(stringMapping);
            Assert.Equal("jsonb", stringMapping!.StoreType);
            using var command = new OpenGaussCommand();
            var parameter = Assert.IsType<OpenGaussParameter>(
                stringMapping.CreateParameter(command, "@json", "{\"x\":1}"));
            Assert.Equal("jsonb", parameter.DataTypeName);

            Assert.Null(source.FindMapping(typeof(JsonElement), "integer"));
        }

        [Fact]
        public void Owned_ToJson_model_and_scalar_query_translate()
        {
            using var context = new JsonContext();
            var property = context.Model.FindEntityType(typeof(JsonPerson))!
                .FindNavigation(nameof(JsonPerson.Profile))!.TargetEntityType
                .GetContainerColumnName();
            Assert.Equal("Profile", property);
            Assert.Contains("jsonb", context.Database.GenerateCreateScript(), StringComparison.OrdinalIgnoreCase);
            var sql = context.People
                .Where(person => person.Profile.Name == "alice")
                .ToQueryString();
            Assert.Contains("->>", sql, StringComparison.Ordinal);
            Assert.Contains("Name", sql, StringComparison.Ordinal);
        }

        [Fact]
        public void Owned_json_primitive_collection_predicate_uses_array_extraction()
        {
            using var context = new JsonContext();
            var sql = context.People
                .Where(person => person.Profile.Tags.Contains("alpha"))
                .ToQueryString();
            Assert.Contains("jsonb_array_elements_text", sql, StringComparison.Ordinal);
        }

        private sealed class JsonContext : DbContext
        {
            public DbSet<JsonPerson> People => Set<JsonPerson>();

            protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
                => optionsBuilder.UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.PG));

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<JsonPerson>(entity =>
                {
                    entity.ToTable("JsonPeople");
                    entity.HasKey(person => person.Id);
                    entity.OwnsOne(person => person.Profile, profile => profile.ToJson());
                });
            }
        }

        private sealed class JsonPerson
        {
            public int Id { get; set; }
            public string? Name { get; set; }
            public JsonProfile Profile { get; set; } = new();
        }

        private sealed class JsonProfile
        {
            public string? Name { get; set; }
            public int Age { get; set; }
            public List<string> Tags { get; set; } = [];
        }
    }
}
