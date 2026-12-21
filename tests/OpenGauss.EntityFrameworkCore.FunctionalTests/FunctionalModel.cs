using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.FunctionalTests
{
    public sealed class Author
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public List<Book> Books { get; set; } = [];
        public Passport? Passport { get; set; }
        public Address Address { get; set; } = new();
    }

    public sealed class Address
    {
        public string City { get; set; } = string.Empty;
        public string? Street { get; set; }
    }

    public sealed class Passport
    {
        public int Id { get; set; }
        public string Number { get; set; } = string.Empty;
        public int AuthorId { get; set; }
        public Author Author { get; set; } = null!;
    }

    public sealed class Book
    {
        public int Id { get; set; }
        public int AuthorId { get; set; }
        public Author Author { get; set; } = null!;
        public string Title { get; set; } = string.Empty;
        public decimal Rating { get; set; }
        public DateTime Created { get; set; }
        public List<Tag> Tags { get; set; } = [];
    }

    public sealed class Tag
    {
        public int Id { get; set; }
        public string Label { get; set; } = string.Empty;
        public List<Book> Books { get; set; } = [];
    }

    public abstract class Publication
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
    }

    public sealed class Article : Publication
    {
        public string Body { get; set; } = string.Empty;
    }

    public sealed class Video : Publication
    {
        public int DurationSeconds { get; set; }
    }

    public sealed class FunctionalContext : DbContext
    {
        private readonly OpenGaussCompatibilityMode _mode;

        public FunctionalContext(OpenGaussCompatibilityMode mode, bool viaCallback = false)
        {
            _mode = mode;
            ViaCallback = viaCallback;
        }

        public bool ViaCallback { get; }
        public DbSet<Author> Authors => Set<Author>();
        public DbSet<Book> Books => Set<Book>();
        public DbSet<Tag> Tags => Set<Tag>();
        public DbSet<Article> Articles => Set<Article>();
        public DbSet<Video> Videos => Set<Video>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            var mode = ViaCallback ? OpenGaussCompatibilityMode.Auto : _mode;
            var connectionString = new OpenGaussConnectionStringBuilder
            {
                Host = "localhost",
                Port = 5432,
                Database = "testdb",
                Username = "tester",
                Password = "secret",
                CompatibilityMode = mode
            }.ConnectionString;
            optionsBuilder.UseOpenGauss(connectionString, options =>
            {
                options.CommandTimeout(23);
                if (ViaCallback)
                {
                    options.CompatibilityMode(_mode);
                }

                options.UseRelationalNulls();
            });
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Author>(b =>
            {
                b.ToTable("Authors", t => t.HasComment("Author records"));
                b.Property(a => a.Name).HasMaxLength(100).HasComment("Display name");
                b.OwnsOne(a => a.Address, owned =>
                {
                    owned.Property(a => a.City).HasColumnName("address_city").HasMaxLength(80);
                    owned.Property(a => a.Street).HasColumnName("address_street").HasMaxLength(120);
                });
            });
            modelBuilder.Entity<Passport>(b =>
            {
                b.HasOne(p => p.Author).WithOne(a => a.Passport).HasForeignKey<Passport>(p => p.AuthorId);
            });
            modelBuilder.Entity<Book>(b =>
            {
                b.Property(x => x.Title).HasMaxLength(200);
                b.Property(x => x.Rating).HasDefaultValue(1.5m).HasPrecision(4, 2);
                b.Property(x => x.Created).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.HasIndex(x => x.Title).HasDatabaseName("IX_Books_Title").HasFilter("1 = 1");
                b.HasOne(x => x.Author).WithMany(a => a.Books).HasForeignKey(x => x.AuthorId)
                    .OnDelete(DeleteBehavior.Cascade);
                b.HasMany(x => x.Tags).WithMany(t => t.Books);
            });
            modelBuilder.Entity<Tag>(b =>
            {
                b.Property(x => x.Label).HasMaxLength(50);
                b.HasIndex(x => x.Label).IsUnique();
            });
            modelBuilder.Entity<Publication>(b =>
            {
                b.ToTable("Publications");
                b.HasDiscriminator<string>("kind");
                b.Property(x => x.Title).HasMaxLength(200);
            });
            modelBuilder.Entity<Article>().HasBaseType<Publication>();
            modelBuilder.Entity<Video>().HasBaseType<Publication>();
        }
    }
}
