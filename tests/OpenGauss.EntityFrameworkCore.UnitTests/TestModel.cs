using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class Blog
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public string? Url { get; set; }

        public bool Active { get; set; }

        public DateTime Created { get; set; }

        public DateTimeOffset Updated { get; set; }

        public DateOnly Day { get; set; }

        public TimeOnly At { get; set; }

        public TimeSpan Duration { get; set; }

        public decimal Score { get; set; }

        public Guid Key { get; set; }

        public byte[] Blob { get; set; } = [];

        public List<Post> Posts { get; set; } = [];
    }

    public sealed class Post
    {
        public long Id { get; set; }

        public int BlogId { get; set; }

        public Blog Blog { get; set; } = null!;

        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        public ulong Big { get; set; }
    }

    public sealed class Tag
    {
        public short Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    public sealed class TestContext : DbContext
    {
        private readonly OpenGaussCompatibilityMode? _mode;
        private readonly string _connectionString;

        public TestContext(OpenGaussCompatibilityMode mode, bool viaCallback = false)
        {
            _mode = viaCallback ? mode : null;
            _connectionString = ConnectionString(viaCallback ? OpenGaussCompatibilityMode.Auto : mode);
        }

        public DbSet<Blog> Blogs => Set<Blog>();
        public DbSet<Post> Posts => Set<Post>();
        public DbSet<Tag> Tags => Set<Tag>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            if (_mode is not null)
            {
                optionsBuilder.UseOpenGauss(
                    _connectionString,
                    options => options.CompatibilityMode(_mode.Value));
            }
            else
            {
                optionsBuilder.UseOpenGauss(_connectionString);
            }
        }

        public static string ConnectionString(OpenGaussCompatibilityMode mode)
            => new OpenGaussConnectionStringBuilder
            {
                Host = "localhost",
                Port = 5432,
                Database = "testdb",
                Username = "tester",
                Password = "secret",
                CompatibilityMode = mode
            }.ConnectionString;
    }
}
