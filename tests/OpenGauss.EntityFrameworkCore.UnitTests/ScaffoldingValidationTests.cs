using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGaussConnector;
using OpenGauss.EntityFrameworkCore.Design;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class ScaffoldingValidationTests
    {
        [Fact]
        public void Reverse_engineering_rejects_multiplexing_before_opening()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var connectionString = new OpenGaussConnectionStringBuilder
            {
                Host = "localhost",
                Port = 5432,
                Database = "testdb",
                Username = "tester",
                Password = "secret",
                Multiplexing = true
            }.ConnectionString;
            using var connection = new OpenGaussConnection(connectionString);
            var factory = new OpenGaussDatabaseModelFactory(
                null!,
                context.GetService<IRelationalTypeMappingSource>());

            var exception = Assert.Throws<InvalidOperationException>(
                () => factory.Create(connection, new DatabaseModelFactoryOptions()));
            Assert.Contains("multiplexing", exception.Message, StringComparison.OrdinalIgnoreCase);
        }
    }
}
