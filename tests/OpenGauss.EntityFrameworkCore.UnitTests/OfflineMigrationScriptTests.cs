using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class Widget
    {
        public int Id { get; set; }
    }

    public sealed class MigrationTestContext : DbContext
    {
        public DbSet<Widget> Widgets => Set<Widget>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseOpenGauss(
                TestContext.ConnectionString(OpenGaussCompatibilityMode.Auto),
                options => options.CompatibilityMode(OpenGaussCompatibilityMode.PG));
    }

    [DbContext(typeof(MigrationTestContext))]
    [Migration("20261222_01_MigrationScriptTest")]
    public sealed class MigrationScriptTestMigration : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
            => migrationBuilder.CreateTable(
                name: "Widgets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                });

        protected override void Down(MigrationBuilder migrationBuilder)
            => migrationBuilder.DropTable(name: "Widgets");

        protected override void BuildTargetModel(ModelBuilder modelBuilder)
            => modelBuilder.Entity("Widgets", entity =>
            {
                entity.Property<int>("Id").HasColumnType("integer").IsRequired();
                entity.HasKey("Id");
            });
    }

    public sealed class OfflineMigrationScriptTests
    {
        [Fact]
        public void Migrator_generates_normal_and_idempotent_scripts_offline()
        {
            using var context = new MigrationTestContext();
            var migrator = context.GetService<IMigrator>();

            var script = migrator.GenerateScript();
            Assert.Contains("CREATE TABLE \"Widgets\"", script, StringComparison.Ordinal);
            Assert.Contains("\"Id\" integer NOT NULL", script, StringComparison.Ordinal);

            var idempotent = migrator.GenerateScript(
                options: MigrationsSqlGenerationOptions.Idempotent);
            Assert.Contains("DO $EF$", idempotent, StringComparison.Ordinal);
            Assert.Contains("IF NOT EXISTS", idempotent, StringComparison.Ordinal);
            Assert.Contains("CREATE TABLE \"Widgets\"", idempotent, StringComparison.Ordinal);
            Assert.Contains("INSERT INTO \"__EFMigrationsHistory\"", idempotent, StringComparison.Ordinal);
            Assert.Contains("20261222_01_MigrationScriptTest", idempotent, StringComparison.Ordinal);
            Assert.Contains("END $EF$;", idempotent, StringComparison.Ordinal);
        }
    }
}
