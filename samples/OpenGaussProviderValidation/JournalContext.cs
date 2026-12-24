using System;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using OpenGaussConnector;
using OpenGaussSamples;

namespace OpenGaussProviderValidation;

public sealed class JournalContext : DbContext
{
    private readonly MigrationProfile _profile;

    internal JournalContext(DbContextOptions<JournalContext> options, MigrationProfile profile) : base(options)
        => _profile = profile;

    public DbSet<Journal> Entries => Set<Journal>();
    public DbSet<JournalLine> Lines => Set<JournalLine>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        var journal = model.Entity<Journal>().ToTable(_profile.Prefix + "J");
        journal.Property(entry => entry.Id).ValueGeneratedNever();
        journal.Property(entry => entry.Title).HasMaxLength(60);
        if (_profile.Revision == 1) journal.Ignore(entry => entry.Notes);
        else journal.Property(entry => entry.Notes).HasMaxLength(80);

        var line = model.Entity<JournalLine>().ToTable(_profile.Prefix + "L");
        line.HasKey(entry => new { entry.JournalId, entry.Number });
        line.Property(entry => entry.Code).HasMaxLength(24);
        line.HasIndex(entry => entry.Code).IsUnique();
        line.HasOne(entry => entry.Journal).WithMany().HasForeignKey(entry => entry.JournalId);
    }
}

public sealed class Journal
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string? Notes { get; set; }
}

public sealed class JournalLine
{
    public int JournalId { get; set; }
    public int Number { get; set; }
    public string Code { get; set; } = "";
    public Journal Journal { get; set; } = null!;
}

public sealed class JournalFactory : IDesignTimeDbContextFactory<JournalContext>
{
    public JournalContext CreateDbContext(string[] args)
    {
        var profile = MigrationProfile.Parse(args);
        return profile.Create(SampleDatabase.OfflineConnection(profile.Mode));
    }
}

internal sealed record MigrationProfile(OpenGaussCompatibilityMode Mode, string Prefix, int Revision)
{
    internal static MigrationProfile Parse(string[] args)
    {
        OpenGaussCompatibilityMode? mode = null;
        string? prefix = null;
        var revision = 2;
        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--mode" when index + 1 < args.Length:
                    if (Enum.TryParse<OpenGaussCompatibilityMode>(args[++index], ignoreCase: true, out var parsed)
                        && parsed != OpenGaussCompatibilityMode.Auto
                        && Enum.IsDefined(parsed))
                    {
                        mode = parsed;
                    }
                    break;
                case "--prefix" when index + 1 < args.Length: prefix = args[++index]; break;
                case "--revision" when index + 1 < args.Length && int.TryParse(args[index + 1], out revision): index++; break;
                default: throw new SampleFailure("Invalid migration sample option. Run Run-Migrations.ps1 -Help.");
            }
        }

        if (mode is null || prefix is null || !Regex.IsMatch(prefix, "\\AEFG_[0-9A-F]{20}\\z")
            || revision is not (1 or 2))
        {
            throw new SampleFailure(
                "Provide PG, A, B, C or D, an EFG_ sample prefix and model revision 1 or 2. Run Run-Migrations.ps1 -Help.");
        }

        return new(mode.Value, prefix, revision);
    }

    internal JournalContext Create(string connection)
    {
        var builder = new DbContextOptionsBuilder<JournalContext>()
            .EnableServiceProviderCaching(false)
            .UseOpenGauss(connection, options => options
                .CompatibilityMode(Mode)
                .MigrationsHistoryTable(Prefix + "H"));
        return new(builder.Options, this);
    }
}
