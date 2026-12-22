using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using Microsoft.EntityFrameworkCore.Design.Internal;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.EntityFrameworkCore.Scaffolding.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using OpenGauss.EntityFrameworkCore.Design;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class ScaffoldingCatalogTests
    {
        [Fact]
        public void Reverse_engineering_reads_supported_catalog_metadata_and_reports_skips()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var reporter = new RecordingReporter();
            var factory = new OpenGaussDatabaseModelFactory(
                reporter,
                context.GetService<IRelationalTypeMappingSource>());
            using var connection = new FakeCatalogConnection();

            var model = factory.ReadModel(connection, new DatabaseModelFactoryOptions());

            Assert.Equal("testdb", model.DatabaseName);
            Assert.Equal("public", model.DefaultSchema);
            Assert.Equal(3, model.Tables.Count);
            var blogs = Assert.IsType<DatabaseTable>(
                model.Tables.Single(table => table.Schema == "public" && table.Name == "Blogs"));
            Assert.Equal("blog's table", blogs.Comment);
            Assert.IsType<DatabaseView>(
                model.Tables.Single(table => table.Schema == "public" && table.Name == "BlogsView"));
            Assert.IsType<DatabaseTable>(
                model.Tables.Single(table => table.Schema == "app" && table.Name == "Authors"));

            var columns = blogs.Columns.ToDictionary(column => column.Name);
            Assert.Equal(ValueGenerated.OnAdd, columns["Id"].ValueGenerated);
            Assert.Null(columns["Id"].DefaultValueSql);
            Assert.Equal(ValueGenerated.OnAdd, columns["IdentityId"].ValueGenerated);
            Assert.Equal("'(x)'", columns["Name"].DefaultValueSql);
            Assert.True(columns["Name"].IsNullable);
            Assert.Equal("text[]", columns["Tags"].StoreType);
            Assert.DoesNotContain("Payload", columns.Keys);

            Assert.NotNull(blogs.PrimaryKey);
            Assert.Equal("pk_blogs", blogs.PrimaryKey!.Name);
            Assert.Equal("Id", Assert.Single(blogs.PrimaryKey.Columns).Name);
            Assert.Equal("u_blogs_name", Assert.Single(blogs.UniqueConstraints).Name);
            var foreignKey = Assert.Single(blogs.ForeignKeys);
            Assert.Equal("fk_blogs_author", foreignKey.Name);
            Assert.Equal(ReferentialAction.Cascade, foreignKey.OnDelete);
            Assert.Equal("AuthorId", Assert.Single(foreignKey.Columns).Name);
            Assert.Equal("Id", Assert.Single(foreignKey.PrincipalColumns).Name);
            Assert.Equal("Authors", foreignKey.PrincipalTable.Name);

            var index = Assert.Single(blogs.Indexes);
            Assert.Equal("ix_blogs_name", index.Name);
            Assert.True(index.IsUnique);
            Assert.Equal("(\"active\" = true)", index.Filter);
            Assert.Equal("Name", Assert.Single(index.Columns).Name);
            Assert.Equal([true], index.IsDescending);

            Assert.Equal(2, model.Sequences.Count);
            var sequence = model.Sequences.Single(item => item.Name == "blogs_id_seq");
            Assert.Equal("public", sequence.Schema);
            Assert.Equal("bigint", sequence.StoreType);
            Assert.Equal(1, sequence.StartValue);
            Assert.Equal(1, sequence.IncrementBy);
            Assert.Equal(1, sequence.MinValue);
            Assert.Equal(long.MaxValue, sequence.MaxValue);
            Assert.False(sequence.IsCyclic);
            Assert.True(model.Sequences.Single(item => item.Name == "author_seq").IsCyclic);

            Assert.Contains(reporter.Warnings, warning => warning.Contains("Payload", StringComparison.Ordinal));
            Assert.Contains(reporter.Warnings, warning => warning.Contains("ix_expr", StringComparison.Ordinal));
            Assert.Contains(reporter.Warnings, warning => warning.Contains("fk_missing_principal", StringComparison.Ordinal));
            Assert.Contains(reporter.Warnings, warning => warning.Contains("fk_bad", StringComparison.Ordinal));
        }

        [Fact]
        public void Reverse_engineering_applies_schema_and_table_filters()
        {
            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var reporter = new RecordingReporter();
            var factory = new OpenGaussDatabaseModelFactory(
                reporter,
                context.GetService<IRelationalTypeMappingSource>());
            using var connection = new FakeCatalogConnection();

            var model = factory.ReadModel(
                connection,
                new DatabaseModelFactoryOptions(tables: ["public.Blogs"], schemas: ["public"]));

            var table = Assert.Single(model.Tables);
            Assert.Equal("Blogs", table.Name);
            Assert.Empty(table.ForeignKeys);
            var sequence = Assert.Single(model.Sequences);
            Assert.Equal("blogs_id_seq", sequence.Name);
            Assert.Contains(reporter.Warnings, warning => warning.Contains("fk_blogs_author", StringComparison.Ordinal));
        }

        private sealed class RecordingReporter : IOperationReporter
        {
            public List<string> Warnings { get; } = [];
            public void WriteError(string message) => Warnings.Add(message);
            public void WriteWarning(string message) => Warnings.Add(message);
            public void WriteInformation(string message) => Warnings.Add(message);
            public void WriteVerbose(string message) => Warnings.Add(message);
        }

        private sealed class FakeCatalogConnection : DbConnection
        {
            private ConnectionState _state = ConnectionState.Closed;

            [System.Diagnostics.CodeAnalysis.AllowNull]
            public override string ConnectionString { get; set; } = string.Empty;
            public override string Database => "testdb";
            public override string DataSource => "catalog";
            public override string ServerVersion => "7.0.0";
            public override ConnectionState State => _state;
            public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
            public override void Close() => _state = ConnectionState.Closed;
            public override void Open() => _state = ConnectionState.Open;
            protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
                => throw new NotSupportedException();
            protected override DbCommand CreateDbCommand() => new FakeCatalogCommand(this);

            public object? Scalar(string sql)
                => sql.Contains("current_schema()", StringComparison.Ordinal) ? "public" : null;

            public DataTable Table(string sql)
            {
                if (sql.Contains("relkind::text AS rel_kind", StringComparison.Ordinal))
                {
                    return Rows(
                        ["schema_name", "table_name", "rel_kind", "comment"],
                        ["public", "Blogs", "r", "blog's table"],
                        ["public", "BlogsView", "v", null],
                        ["app", "Authors", "r", "author table"]);
                }

                if (sql.Contains("con.conname AS constraint_name", StringComparison.Ordinal))
                {
                    return Rows(
                        ["schema_name", "table_name", "constraint_name", "constraint_type", "conkey", "confkey",
                            "principal_schema", "principal_table", "delete_action"],
                        ["public", "Blogs", "pk_blogs", "p", "1", "", null, null, null],
                        ["public", "Blogs", "u_blogs_name", "u", "2", "", null, null, null],
                        ["public", "Blogs", "fk_blogs_author", "f", "4", "1", "app", "Authors", "c"],
                        ["public", "Blogs", "fk_bad", "f", "6", "1", "app", "Authors", "a"],
                        ["public", "Blogs", "fk_missing_principal", "f", "4", "1", "app", "Missing", "a"]);
                }

                if (sql.Contains("FROM pg_catalog.pg_index AS ix", StringComparison.Ordinal))
                {
                    return Rows(
                        ["schema_name", "table_name", "index_name", "is_unique", "filter_expression", "index_keys",
                            "index_options"],
                        ["public", "Blogs", "ix_blogs_name", true, "(\"active\" = true)", "2", "1"],
                        ["public", "Blogs", "ix_expr", false, null, "0", "0"]);
                }

                if (sql.Contains("FROM information_schema.sequences", StringComparison.Ordinal))
                {
                    return Rows(
                        ["sequence_schema", "sequence_name", "data_type", "start_value", "increment", "minimum_value",
                            "maximum_value", "cycle_option"],
                        ["public", "blogs_id_seq", "bigint", "1", "1", "1", "9223372036854775807", "NO"],
                        ["app", "author_seq", "integer", "10", "5", "1", "100", "YES"]);
                }

                if (sql.Contains("relkind IN ('r', 'p', 'm', 'f')", StringComparison.Ordinal))
                {
                    return Rows(
                        ["schema_name", "table_name", "attnum", "column_name"],
                        ["public", "Blogs", 1, "Id"],
                        ["public", "Blogs", 2, "Name"],
                        ["public", "Blogs", 3, "IdentityId"],
                        ["public", "Blogs", 4, "AuthorId"],
                        ["public", "Blogs", 5, "Tags"],
                        ["public", "Blogs", 6, "Payload"],
                        ["app", "Authors", 1, "Id"],
                        ["app", "Authors", 2, "Name"]);
                }

                if (sql.Contains("col_description(c.oid, a.attnum) AS comment", StringComparison.Ordinal))
                {
                    return Rows(
                        ["schema_name", "table_name", "attnum", "column_name", "store_type", "not_null",
                            "default_expr", "comment", "is_identity"],
                        ["public", "Blogs", 1, "Id", "integer", true,
                            "nextval('\"public\".\"blogs_id_seq\"'::regclass)", "id", false],
                        ["public", "Blogs", 2, "Name", "character varying(50)", false, "'(x)'", null, false],
                        ["public", "Blogs", 3, "IdentityId", "integer", true, null, null, true],
                        ["public", "Blogs", 4, "AuthorId", "integer", true, null, null, false],
                        ["public", "Blogs", 5, "Tags", "text[]", false, null, null, false],
                        ["public", "Blogs", 6, "Payload", "jsonb", false, null, null, false],
                        ["public", "BlogsView", 1, "Id", "integer", true, null, null, false],
                        ["app", "Authors", 1, "Id", "integer", true, null, null, false],
                        ["app", "Authors", 2, "Name", "text", false, null, null, false]);
                }

                throw new InvalidOperationException($"Unexpected catalog query: {sql}");
            }

            private static DataTable Rows(string[] columns, params object?[][] rows)
            {
                var table = new DataTable();
                foreach (var column in columns)
                {
                    table.Columns.Add(column, typeof(object));
                }

                foreach (var values in rows)
                {
                    var row = table.NewRow();
                    for (var i = 0; i < columns.Length; i++)
                    {
                        row[i] = values[i] ?? DBNull.Value;
                    }

                    table.Rows.Add(row);
                }

                return table;
            }
        }

        private sealed class FakeCatalogCommand : DbCommand
        {
            private readonly FakeCatalogConnection _connection;
            private readonly FakeParameterCollection _parameters = new();
            private string? _commandText;

            public FakeCatalogCommand(FakeCatalogConnection connection)
                => _connection = connection;

            [System.Diagnostics.CodeAnalysis.AllowNull]
            public override string CommandText { get => _commandText!; set => _commandText = value; }
            public override int CommandTimeout { get; set; }
            public override CommandType CommandType { get; set; }
            public override bool DesignTimeVisible { get; set; }
            public override UpdateRowSource UpdatedRowSource { get; set; }
            protected override DbConnection? DbConnection { get; set; }
            protected override DbParameterCollection DbParameterCollection => _parameters;
            protected override DbTransaction? DbTransaction { get; set; }
            public override void Cancel()
            {
            }

            public override int ExecuteNonQuery() => 0;
            public override object? ExecuteScalar() => _connection.Scalar(CommandText);
            public override void Prepare()
            {
            }

            protected override DbParameter CreateDbParameter() => new OpenGaussConnector.OpenGaussParameter();

            protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
                => _connection.Table(CommandText).CreateDataReader();
        }

        private sealed class FakeParameterCollection : DbParameterCollection
        {
            private readonly List<DbParameter> _items = [];

            public override int Count => _items.Count;
            public override object SyncRoot => this;
            public override int Add(object value)
            {
                _items.Add((DbParameter)value);
                return _items.Count - 1;
            }
            public override void AddRange(Array values)
            {
                foreach (var value in values)
                {
                    Add(value!);
                }
            }
            public override void Clear() => _items.Clear();
            public override bool Contains(object value) => _items.Contains((DbParameter)value);
            public override bool Contains(string value) => _items.Any(item => item.ParameterName == value);
            public override void CopyTo(Array array, int index) => ((ICollection)_items).CopyTo(array, index);
            public override IEnumerator GetEnumerator() => _items.GetEnumerator();
            public override int IndexOf(object value) => _items.IndexOf((DbParameter)value);
            public override int IndexOf(string parameterName)
                => _items.FindIndex(item => item.ParameterName == parameterName);
            public override void Insert(int index, object value) => _items.Insert(index, (DbParameter)value);
            public override void Remove(object value) => _items.Remove((DbParameter)value);
            public override void RemoveAt(int index) => _items.RemoveAt(index);
            public override void RemoveAt(string parameterName)
            {
                var index = IndexOf(parameterName);
                if (index >= 0)
                {
                    _items.RemoveAt(index);
                }
            }
            protected override DbParameter GetParameter(int index) => _items[index];
            protected override DbParameter GetParameter(string parameterName) => _items[IndexOf(parameterName)];
            protected override void SetParameter(int index, DbParameter value) => _items[index] = value;
            protected override void SetParameter(string parameterName, DbParameter value)
                => _items[IndexOf(parameterName)] = value;
        }
    }
}
