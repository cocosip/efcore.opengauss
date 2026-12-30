using System;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGauss.EntityFrameworkCore.Infrastructure;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class ValidationAndStrategyTests
    {
        [Fact]
        public void Options_builder_validates_arguments()
        {
            var cs = TestContext.ConnectionString(OpenGaussCompatibilityMode.PG);
            Assert.Throws<ArgumentException>(() => new DbContextOptionsBuilder().UseOpenGauss(" "));
            Assert.Throws<ArgumentException>(() => new DbContextOptionsBuilder().UseOpenGauss((string)null!));
            Assert.Throws<ArgumentException>(() => new DbContextOptionsBuilder().UseOpenGauss(new FakeDbConnection()));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new DbContextOptionsBuilder().UseOpenGauss(cs, o => o.CommandTimeout(-1)));
            Assert.Throws<ArgumentException>(() =>
                new DbContextOptionsBuilder().UseOpenGauss(cs, o => o.MigrationsAssembly(" ")));
            Assert.Throws<ArgumentNullException>(() =>
                new DbContextOptionsBuilder().UseOpenGauss(cs, o => o.MigrationsAssembly((System.Reflection.Assembly)null!)));
            Assert.Throws<ArgumentException>(() =>
                new DbContextOptionsBuilder().UseOpenGauss(cs, o => o.MigrationsHistoryTable(" ")));
            Assert.Throws<ArgumentException>(() =>
                new DbContextOptionsBuilder().UseOpenGauss(cs, o => o.MigrationsHistoryTable("h", " ")));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new DbContextOptionsBuilder().UseOpenGauss(cs, o =>
                    o.UseQuerySplittingBehavior((QuerySplittingBehavior)99)));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new DbContextOptionsBuilder().UseOpenGauss(cs, o => o.EnableRetryOnFailure(-1)));
            Assert.Throws<ArgumentException>(() =>
                new DbContextOptionsBuilder().UseOpenGauss(cs, o =>
                    o.EnableRetryOnFailure(additionalErrorCodes: ["4000"])));
            Assert.Throws<ArgumentException>(() =>
                new DbContextOptionsBuilder().UseOpenGauss(cs, o =>
                    o.EnableRetryOnFailure(additionalErrorCodes: ["4000a"])));
            Assert.Throws<ArgumentException>(() =>
                new DbContextOptionsBuilder().UseOpenGauss(cs, o =>
                    o.EnableRetryOnFailure(additionalErrorCodes: new string[] { null! })));

            // Immutable With* copies preserve earlier relational options.
            var options = new DbContextOptionsBuilder()
                .UseOpenGauss(cs, o =>
                {
                    o.CommandTimeout(12);
                    o.EnableRetryOnFailure(2, TimeSpan.FromMilliseconds(1), ["P0001"]);
                    o.UseRelationalNulls();
                    o.MigrationsHistoryTable("history", "app");
                    o.CompatibilityMode(OpenGaussCompatibilityMode.C);
                })
                .Options;
            var extension = options.FindExtension<Internal.OpenGaussOptionsExtension>()!;
            Assert.Equal(12, extension.CommandTimeout);
            Assert.True(extension.UseRelationalNulls);
            Assert.Equal("history", extension.MigrationsHistoryTableName);
            Assert.Equal("app", extension.MigrationsHistoryTableSchema);
            Assert.Equal(OpenGaussCompatibilityMode.C, extension.CompatibilityMode);
        }

        [Fact]
        public void Multiplexing_is_rejected_before_connecting()
        {
            var builder = new OpenGaussConnectionStringBuilder()
            {
                Host = "localhost",
                Port = 5432,
                Database = "testdb",
                Username = "tester",
                Password = "secret",
                Multiplexing = true
            };
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var options = new DbContextOptionsBuilder()
                .UseOpenGauss(builder.ConnectionString, o => o.CompatibilityMode(OpenGaussCompatibilityMode.PG))
                .Options;
            using var badContext = new BadConnectionContext(options);
            var ex = Assert.Throws<InvalidOperationException>(() => badContext.Database.GetDbConnection());
            Assert.Contains("multiplexing", ex.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Retry_strategy_retries_transient_and_custom_codes_only()
        {
            var options = new DbContextOptionsBuilder()
                .UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.PG), o =>
                    o.EnableRetryOnFailure(2, TimeSpan.FromMilliseconds(1), ["P0001"]))
                .Options;
            using var context = new RetryContext(options);
            var strategy = context.Database.CreateExecutionStrategy();

            var attempts = 0;
            var result = strategy.Execute(() =>
            {
                attempts++;
                if (attempts < 3)
                {
                    throw new PostgresException("serialization", "ERROR", "ERROR", "40001");
                }

                return 42;
            });
            Assert.Equal(42, result);
            Assert.Equal(3, attempts);

            attempts = 0;
            var custom = strategy.Execute(() =>
            {
                attempts++;
                if (attempts == 1)
                {
                    throw new PostgresException("custom", "ERROR", "ERROR", "P0001");
                }

                return 7;
            });
            Assert.Equal(7, custom);
            Assert.Equal(2, attempts);

            attempts = 0;
            var adminTermination = strategy.Execute(() =>
            {
                attempts++;
                if (attempts == 1)
                {
                    throw new PostgresException(
                        "terminating connection due to administrator command",
                        "FATAL",
                        "FATAL",
                        "57P01");
                }

                return 11;
            });
            Assert.Equal(11, adminTermination);
            Assert.Equal(2, attempts);

            attempts = 0;
            Assert.Throws<PostgresException>(() => strategy.Execute(() =>
            {
                attempts++;
                throw new PostgresException("syntax", "ERROR", "ERROR", "42601");
            }));
            Assert.Equal(1, attempts);

            attempts = 0;
            Assert.Throws<InvalidOperationException>(() => strategy.Execute(() =>
            {
                attempts++;
                throw new InvalidOperationException("not transient");
            }));
            Assert.Equal(1, attempts);

            attempts = 0;
            Assert.Throws<OperationCanceledException>(() => strategy.Execute(() =>
            {
                attempts++;
                throw new OperationCanceledException();
            }));
            Assert.Equal(1, attempts);
        }

        [Fact]
        public void Retry_strategy_retries_retry_limit_and_io_wrapped_connector_errors()
        {
            var options = new DbContextOptionsBuilder()
                .UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.PG), o =>
                    o.EnableRetryOnFailure(1, TimeSpan.FromMilliseconds(1), null))
                .Options;
            using var context = new RetryContext(options);
            var strategy = context.Database.CreateExecutionStrategy();

            var attempts = 0;
            Assert.Throws<RetryLimitExceededException>(() => strategy.Execute(() =>
            {
                attempts++;
                throw new TimeoutException("slow");
            }));
            Assert.Equal(2, attempts);

            attempts = 0;
            var value = strategy.Execute(() =>
            {
                attempts++;
                if (attempts == 1)
                {
                    throw new OpenGaussException("io", new IOException("broken"));
                }

                return "ok";
            });
            Assert.Equal("ok", value);
            Assert.Equal(2, attempts);

            attempts = 0;
            var socket = strategy.Execute(() =>
            {
                attempts++;
                if (attempts == 1)
                {
                    throw new OpenGaussException("socket", new SocketException());
                }

                return "ok";
            });
            Assert.Equal("ok", socket);
            Assert.Equal(2, attempts);
        }

        [Fact]
        public async Task Default_strategy_does_not_retry_and_database_create_attempts_connection()
        {
            var options = new DbContextOptionsBuilder()
                .UseOpenGauss(TestContext.ConnectionString(OpenGaussCompatibilityMode.PG))
                .Options;
            using var context = new RetryContext(options);
            var strategy = context.Database.CreateExecutionStrategy();
            Assert.IsType<NonRetryingExecutionStrategy>(strategy);
            var attempts = 0;
            Assert.Throws<PostgresException>(() => strategy.Execute(() =>
            {
                attempts++;
                throw new PostgresException("serialization", "ERROR", "ERROR", "40001");
            }));
            Assert.Equal(1, attempts);

            var creator = context.GetService<Microsoft.EntityFrameworkCore.Storage.IRelationalDatabaseCreator>();
            Assert.ThrowsAny<OpenGaussException>(() => creator.Create());
            await Assert.ThrowsAnyAsync<OpenGaussException>(
                () => creator.CreateAsync(Xunit.TestContext.Current.CancellationToken));
        }

        private sealed class BadConnectionContext : DbContext
        {
            public BadConnectionContext(DbContextOptions options)
                : base(options)
            {
            }
        }

        private sealed class RetryContext : DbContext
        {
            public RetryContext(DbContextOptions options)
                : base(options)
            {
            }
        }

        private sealed class FakeDbConnection : DbConnection
        {
            [System.Diagnostics.CodeAnalysis.AllowNull]
            public override string ConnectionString { get; set; } = string.Empty;
            public override string Database => string.Empty;
            public override string DataSource => string.Empty;
            public override string ServerVersion => string.Empty;
            public override System.Data.ConnectionState State => System.Data.ConnectionState.Closed;
            public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
            public override void Close() { }
            public override void Open() => throw new NotSupportedException();
            protected override DbTransaction BeginDbTransaction(System.Data.IsolationLevel isolationLevel)
                => throw new NotSupportedException();
            protected override DbCommand CreateDbCommand() => throw new NotSupportedException();
        }
    }
}
