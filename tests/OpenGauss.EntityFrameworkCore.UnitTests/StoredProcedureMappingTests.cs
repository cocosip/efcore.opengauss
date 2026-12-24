using System.Data;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class StoredProcedureMappingTests
    {
        [Fact]
        public void Stored_procedure_mapping_tracks_input_output_and_original_parameters()
        {
            using var context = new StoredProcedureModelContext();
            var entityType = context.Model.FindEntityType(typeof(StoredProcedureItem))!;
            var insert = entityType.GetInsertStoredProcedure()!;
            Assert.Equal("live_sp_insert_item", insert.Name);
            Assert.Equal("gaussdb", insert.Schema);
            var insertName = insert.Parameters.Single(parameter => parameter.PropertyName == "Name");
            Assert.Equal("p_name", insertName.Name);
            Assert.Equal(ParameterDirection.Input, insertName.Direction);
            var insertId = insert.Parameters.Single(parameter => parameter.PropertyName == "Id");
            Assert.Equal("p_id", insertId.Name);
            Assert.Equal(ParameterDirection.Output, insertId.Direction);

            var update = entityType.GetUpdateStoredProcedure()!;
            var updateId = update.Parameters.Single(parameter => parameter.PropertyName == "Id");
            Assert.True(updateId.ForOriginalValue);
            var rowsAffected = update.FindRowsAffectedParameter();
            Assert.NotNull(rowsAffected);
            Assert.Equal("p_rows", rowsAffected!.Name);
            Assert.True(rowsAffected.ForRowsAffected);

            var delete = entityType.GetDeleteStoredProcedure()!;
            var deleteId = delete.Parameters.Single(parameter => parameter.PropertyName == "Id");
            Assert.True(deleteId.ForOriginalValue);
            Assert.NotNull(delete.FindRowsAffectedParameter());
        }

        private sealed class StoredProcedureModelContext : DbContext
        {
            public DbSet<StoredProcedureItem> Items => Set<StoredProcedureItem>();

            protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
                => optionsBuilder.UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.PG));

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<StoredProcedureItem>(entity =>
                {
                    entity.ToTable("StoredProcedureItems");
                    entity.HasKey(item => item.Id);
                    entity.Property(item => item.Id).ValueGeneratedOnAdd();
                    entity.InsertUsingStoredProcedure("live_sp_insert_item", "gaussdb", sp => sp
                        .HasParameter(item => item.Name, parameter => parameter.HasName("p_name"))
                        .HasParameter(item => item.Id, parameter => parameter.HasName("p_id").IsOutput()));
                    entity.UpdateUsingStoredProcedure("live_sp_update_item", "gaussdb", sp => sp
                        .HasOriginalValueParameter(item => item.Id, parameter => parameter.HasName("p_id"))
                        .HasParameter(item => item.Name, parameter => parameter.HasName("p_name"))
                        .HasRowsAffectedParameter(parameter => parameter.HasName("p_rows")));
                    entity.DeleteUsingStoredProcedure("live_sp_delete_item", "gaussdb", sp => sp
                        .HasOriginalValueParameter(item => item.Id, parameter => parameter.HasName("p_id"))
                        .HasRowsAffectedParameter(parameter => parameter.HasName("p_rows")));
                });
            }
        }

        private sealed class StoredProcedureItem
        {
            public int Id { get; set; }
            public string Name { get; set; } = string.Empty;
        }
    }
}
