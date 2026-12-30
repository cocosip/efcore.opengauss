#pragma warning disable EF1003
using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.TestModels.Operators;
using Microsoft.EntityFrameworkCore.TestUtilities;
using OpenGauss.EntityFrameworkCore.Internal;

namespace OpenGauss.EntityFrameworkCore.QuerySpecificationTests;

public sealed partial class AdHocQuerySplittingQueryTests
    : AdHocQuerySplittingQueryTestBase, IAsyncLifetime
{
    ValueTask IAsyncLifetime.InitializeAsync() => new(base.InitializeAsync());

    ValueTask IAsyncDisposable.DisposeAsync() => new(base.DisposeAsync());

    private static readonly FieldInfo QuerySplittingBehaviorField =
        typeof(RelationalOptionsExtension).GetField(
            "_querySplittingBehavior",
            BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new MissingFieldException(
            typeof(RelationalOptionsExtension).FullName,
            "_querySplittingBehavior");

    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    protected override DbContextOptionsBuilder SetQuerySplittingBehavior(
        DbContextOptionsBuilder optionsBuilder,
        QuerySplittingBehavior splittingBehavior)
    {
        var extension = optionsBuilder.Options.FindExtension<OpenGaussOptionsExtension>()
            ?? throw new InvalidOperationException("The openGauss options extension is missing.");
        extension = (OpenGaussOptionsExtension)extension.WithUseQuerySplittingBehavior(splittingBehavior);
        ((IDbContextOptionsBuilderInfrastructure)optionsBuilder).AddOrUpdateExtension(extension);
        return optionsBuilder;
    }

    protected override DbContextOptionsBuilder ClearQuerySplittingBehavior(DbContextOptionsBuilder optionsBuilder)
    {
        var extension = optionsBuilder.Options.FindExtension<OpenGaussOptionsExtension>()
            ?? throw new InvalidOperationException("The openGauss options extension is missing.");
        QuerySplittingBehaviorField.SetValue(extension, null);
        ((IDbContextOptionsBuilderInfrastructure)optionsBuilder).AddOrUpdateExtension(extension);
        return optionsBuilder;
    }
}

public sealed partial class AdHocManyToManyQueryTests
    : AdHocManyToManyQueryRelationalTestBase, IAsyncLifetime
{
    ValueTask IAsyncLifetime.InitializeAsync() => new(base.InitializeAsync());

    ValueTask IAsyncDisposable.DisposeAsync() => new(base.DisposeAsync());

    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;
}

public sealed partial class AdHocQueryFiltersQueryTests
    : AdHocQueryFiltersQueryRelationalTestBase, IAsyncLifetime
{
    ValueTask IAsyncLifetime.InitializeAsync() => new(base.InitializeAsync());

    ValueTask IAsyncDisposable.DisposeAsync() => new(base.DisposeAsync());

    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    [Fact]
    public override async Task GroupJoin_SelectMany_gets_flattened()
    {
        if (QuerySpecificationEnvironment.Mode != OpenGaussConnector.OpenGaussCompatibilityMode.A)
        {
            await base.GroupJoin_SelectMany_gets_flattened();
            return;
        }

        // A mode maps the empty string to NULL, so the official expected "" default for the
        // unmatched left-join row cannot be produced; assert the A-mode NULL result instead.
        var contextFactory = await InitializeAsync<Context19708>(seed: c => c.SeedAsync());
        using (var context = contextFactory.CreateContext())
        {
            var query = context.CustomerFilters.ToList();
        }

        using (var context = contextFactory.CreateContext())
        {
            var query = context.Set<Context19708.CustomerView19708>().ToList();
            Assert.Collection(
                query,
                t => AssertCustomerView(t, 1, "First", 1, "FirstChild"),
                t => AssertCustomerView(t, 2, "Second", 2, "SecondChild1"),
                t => AssertCustomerView(t, 2, "Second", 3, "SecondChild2"),
                t => AssertCustomerView(t, 3, "Third", null, null));
        }

        static void AssertCustomerView(
            Context19708.CustomerView19708 actual,
            int id,
            string name,
            int? customerMembershipId,
            string? customerMembershipName)
        {
            Assert.Equal(id, actual.Id);
            Assert.Equal(name, actual.Name);
            Assert.Equal(customerMembershipId, actual.CustomerMembershipId);
            Assert.Equal(customerMembershipName, actual.CustomerMembershipName);
        }
    }
}

public sealed partial class AdHocNavigationsQueryTests
    : AdHocNavigationsQueryRelationalTestBase, IAsyncLifetime
{
    ValueTask IAsyncLifetime.InitializeAsync() => new(base.InitializeAsync());

    ValueTask IAsyncDisposable.DisposeAsync() => new(base.DisposeAsync());

    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    protected override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
        => base.AddOptions(builder)
            .ConfigureWarnings(warnings => warnings.Log(RelationalEventId.MultipleCollectionIncludeWarning));

    [Fact(Skip = "The official seed uses DateTimeKind.Local; the provider contract requires Unspecified for timestamp without time zone.")]
    public override Task Reference_include_on_derived_type_with_sibling_works()
        => base.Reference_include_on_derived_type_with_sibling_works();
}

public sealed partial class AdHocAdvancedMappingsQueryTests
    : AdHocAdvancedMappingsQueryRelationalTestBase, IAsyncLifetime
{
    ValueTask IAsyncLifetime.InitializeAsync() => new(base.InitializeAsync());

    ValueTask IAsyncDisposable.DisposeAsync() => new(base.DisposeAsync());

    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    [Theory]
    [InlineData(null, "")]
    [InlineData(1, " (Scale = 1)")]
    [InlineData(2, " (Scale = 2)")]
    [InlineData(3, " (Scale = 3)")]
    [InlineData(4, " (Scale = 4)")]
    [InlineData(5, " (Scale = 5)")]
    [InlineData(6, " (Scale = 6)")]
    [InlineData(7, " (Scale = 7)")]
    public override Task Query_generates_correct_datetime2_parameter_definition(int? fractionalSeconds, string postfix)
        => fractionalSeconds == 7
            ? Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                () => base.Query_generates_correct_datetime2_parameter_definition(fractionalSeconds, postfix))
            : base.Query_generates_correct_datetime2_parameter_definition(fractionalSeconds, postfix);

    [Theory]
    [InlineData(null, "")]
    [InlineData(1, " (Scale = 1)")]
    [InlineData(2, " (Scale = 2)")]
    [InlineData(3, " (Scale = 3)")]
    [InlineData(4, " (Scale = 4)")]
    [InlineData(5, " (Scale = 5)")]
    [InlineData(6, " (Scale = 6)")]
    [InlineData(7, " (Scale = 7)")]
    public override Task Query_generates_correct_datetimeoffset_parameter_definition(int? fractionalSeconds, string postfix)
        => fractionalSeconds == 7
            ? Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                () => base.Query_generates_correct_datetimeoffset_parameter_definition(fractionalSeconds, postfix))
            : base.Query_generates_correct_datetimeoffset_parameter_definition(fractionalSeconds, postfix);

    [Theory]
    [InlineData(null, "")]
    [InlineData(1, " (Scale = 1)")]
    [InlineData(2, " (Scale = 2)")]
    [InlineData(3, " (Scale = 3)")]
    [InlineData(4, " (Scale = 4)")]
    [InlineData(5, " (Scale = 5)")]
    [InlineData(6, " (Scale = 6)")]
    [InlineData(7, " (Scale = 7)")]
    public override Task Query_generates_correct_timespan_parameter_definition(int? fractionalSeconds, string postfix)
        => fractionalSeconds == 7
            ? Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                () => base.Query_generates_correct_timespan_parameter_definition(fractionalSeconds, postfix))
            : base.Query_generates_correct_timespan_parameter_definition(fractionalSeconds, postfix);
}

public sealed partial class AdHocComplexTypeQueryTests
    : AdHocComplexTypeQueryTestBase, IAsyncLifetime
{
    ValueTask IAsyncLifetime.InitializeAsync() => new(base.InitializeAsync());

    ValueTask IAsyncDisposable.DisposeAsync() => new(base.DisposeAsync());

    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;
}

public sealed partial class AdHocMiscellaneousQueryTests
    : AdHocMiscellaneousQueryRelationalTestBase, IAsyncLifetime
{
    ValueTask IAsyncLifetime.InitializeAsync() => new(base.InitializeAsync());

    ValueTask IAsyncDisposable.DisposeAsync() => new(base.DisposeAsync());

    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    [Theory(Skip = "The official test maps a SQL Server 'datetime' UDF store type, which is outside the supported openGauss scalar mapping contract.")]
    [InlineData(false)]
    [InlineData(true)]
    public override Task StoreType_for_UDF_used(bool async)
        => base.StoreType_for_UDF_used(async);

    protected override async Task Seed2951(Context2951 context)
    {
        var helper = context.GetService<ISqlGenerationHelper>();
        var table = helper.DelimitIdentifier("ZeroKey");
        var id = helper.DelimitIdentifier("Id");
        await context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS " + table);
        await context.Database.ExecuteSqlRawAsync("CREATE TABLE " + table + " (" + id + " int)");
        await context.Database.ExecuteSqlRawAsync("INSERT INTO " + table + " (" + id + ") VALUES (NULL)");
    }
}

public sealed partial class ToSqlQueryTests
    : ToSqlQueryTestBase, IAsyncLifetime
{
    ValueTask IAsyncLifetime.InitializeAsync() => new(base.InitializeAsync());

    ValueTask IAsyncDisposable.DisposeAsync() => new(base.DisposeAsync());

    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    [Theory(Skip = "The official test uses unquoted raw SQL identifiers; PostgreSQL-compatible openGauss folds them to lowercase while EF quotes mixed-case table names.")]
    [InlineData(false)]
    [InlineData(true)]
    public override Task Entity_type_with_navigation_mapped_to_SqlQuery(bool async)
        => base.Entity_type_with_navigation_mapped_to_SqlQuery(async);
}

public sealed partial class OwnedEntityQueryTests
    : OwnedEntityQueryRelationalTestBase, IAsyncLifetime
{
    ValueTask IAsyncLifetime.InitializeAsync() => new(base.InitializeAsync());

    ValueTask IAsyncDisposable.DisposeAsync() => new(base.DisposeAsync());

    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    protected override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
        => base.AddOptions(builder)
            .ConfigureWarnings(warnings => warnings.Log(RelationalEventId.MultipleCollectionIncludeWarning));

    [Theory(Skip = "The EF 9.0.0 official collection projection orders owned rows only by the principal key; openGauss returns the tied rows in a different order.")]
    [InlineData(false)]
    [InlineData(true)]
    public override Task Projecting_correlated_collection_property_for_owned_entity(bool async)
        => base.Projecting_correlated_collection_property_for_owned_entity(async);
}

public sealed partial class SharedTypeQueryTests
    : SharedTypeQueryRelationalTestBase, IAsyncLifetime
{
    ValueTask IAsyncLifetime.InitializeAsync() => new(base.InitializeAsync());

    ValueTask IAsyncDisposable.DisposeAsync() => new(base.DisposeAsync());

    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    [Theory(Skip = "Official test is not usable on PostgreSQL-compatible identifiers (dotnet/efcore#25661): unquoted raw SQL folds to lowercase while EF quotes the table.")]
    [InlineData(false)]
    [InlineData(true)]
    public override Task Can_use_shared_type_entity_type_in_query_filter_with_from_sql(bool async)
        => base.Can_use_shared_type_entity_type_in_query_filter_with_from_sql(async);
}

public sealed partial class NonSharedPrimitiveCollectionsQueryTests
    : NonSharedPrimitiveCollectionsQueryRelationalTestBase, IAsyncLifetime
{
    ValueTask IAsyncLifetime.InitializeAsync() => new(base.InitializeAsync());

    ValueTask IAsyncDisposable.DisposeAsync() => new(base.DisposeAsync());

    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    [Fact]
    public override Task Column_collection_inside_json_owned_entity()
        => base.Column_collection_inside_json_owned_entity();

    [Fact(Skip = "Provider intentionally supports rectangular rank-2 arrays (MAP-07); the official test asserts multidimensional arrays are unsupported.")]
    public override Task Multidimensional_array_is_not_supported()
        => base.Multidimensional_array_is_not_supported();

    protected override DbContextOptionsBuilder SetTranslateParameterizedCollectionsToConstants(
        DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder;

    protected override DbContextOptionsBuilder SetTranslateParameterizedCollectionsToParameters(
        DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder;
}

public sealed partial class OperatorsQueryTests
    : OperatorsQueryTestBase, IAsyncLifetime
{
    ValueTask IAsyncLifetime.InitializeAsync() => new(base.InitializeAsync());

    ValueTask IAsyncDisposable.DisposeAsync() => new(base.DisposeAsync());

    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    protected override Task Seed(OperatorsContext ctx)
    {
        ctx.Set<OperatorEntityString>().AddRange(ExpectedData.OperatorEntitiesString);
        ctx.Set<OperatorEntityInt>().AddRange(ExpectedData.OperatorEntitiesInt);
        ctx.Set<OperatorEntityNullableInt>().AddRange(ExpectedData.OperatorEntitiesNullableInt);
        ctx.Set<OperatorEntityLong>().AddRange(ExpectedData.OperatorEntitiesLong);
        ctx.Set<OperatorEntityBool>().AddRange(ExpectedData.OperatorEntitiesBool);
        ctx.Set<OperatorEntityNullableBool>().AddRange(ExpectedData.OperatorEntitiesNullableBool);
        return ctx.SaveChangesAsync();
    }

    [Fact]
    public override Task Bitwise_and_on_expression_with_like_and_null_check_being_compared_to_false()
        => base.Bitwise_and_on_expression_with_like_and_null_check_being_compared_to_false();

    [Fact]
    public override Task Complex_predicate_with_bitwise_and_modulo_and_negation()
        => base.Complex_predicate_with_bitwise_and_modulo_and_negation();

    [Fact]
    public override Task Or_on_two_nested_binaries_and_another_simple_comparison()
        => base.Or_on_two_nested_binaries_and_another_simple_comparison();

    [Fact]
    public override Task Projection_with_not_and_negation_on_integer()
        => base.Projection_with_not_and_negation_on_integer();

    [Theory]
    [MemberData(nameof(IsAsyncData))]
    public override Task Concat_and_json_scalar(bool async)
        => base.Concat_and_json_scalar(async);
}

public sealed partial class EntitySplittingQueryTests
    : EntitySplittingQueryTestBase, IAsyncLifetime
{
    ValueTask IAsyncLifetime.InitializeAsync() => new(base.InitializeAsync());

    ValueTask IAsyncDisposable.DisposeAsync() => new(base.DisposeAsync());

    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    protected override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
        => base.AddOptions(builder)
            .ConfigureWarnings(warnings => warnings.Log(RelationalEventId.MultipleCollectionIncludeWarning));
}
