#pragma warning disable EF1003
using System;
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

public sealed class AdHocQuerySplittingQueryTests(NonSharedFixture fixture)
    : AdHocQuerySplittingQueryTestBase(fixture)
{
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

public sealed class AdHocManyToManyQueryTests(NonSharedFixture fixture)
    : AdHocManyToManyQueryRelationalTestBase(fixture)
{
    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;
}

public sealed class AdHocQueryFiltersQueryTests(NonSharedFixture fixture)
    : AdHocQueryFiltersQueryRelationalTestBase(fixture)
{
    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;
}

public sealed class AdHocNavigationsQueryTests(NonSharedFixture fixture)
    : AdHocNavigationsQueryRelationalTestBase(fixture)
{
    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    protected override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
        => base.AddOptions(builder)
            .ConfigureWarnings(warnings => warnings.Log(RelationalEventId.MultipleCollectionIncludeWarning));

    [Fact(Skip = "The official seed uses DateTimeKind.Local; the provider contract requires Unspecified for timestamp without time zone.")]
    public override Task Reference_include_on_derived_type_with_sibling_works()
        => base.Reference_include_on_derived_type_with_sibling_works();
}

public sealed class AdHocAdvancedMappingsQueryTests(NonSharedFixture fixture)
    : AdHocAdvancedMappingsQueryRelationalTestBase(fixture)
{
    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    public override Task Query_generates_correct_datetime2_parameter_definition(int? fractionalSeconds, string postfix)
        => fractionalSeconds == 7
            ? Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                () => base.Query_generates_correct_datetime2_parameter_definition(fractionalSeconds, postfix))
            : base.Query_generates_correct_datetime2_parameter_definition(fractionalSeconds, postfix);

    [Theory(Skip = "openGauss/connector supports only zero-offset DateTimeOffset values for timestamp with time zone.")]
    [InlineData(null, "")]
    public override Task Query_generates_correct_datetimeoffset_parameter_definition(int? fractionalSeconds, string postfix)
        => base.Query_generates_correct_datetimeoffset_parameter_definition(fractionalSeconds, postfix);

    public override Task Query_generates_correct_timespan_parameter_definition(int? fractionalSeconds, string postfix)
        => fractionalSeconds == 7
            ? Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                () => base.Query_generates_correct_timespan_parameter_definition(fractionalSeconds, postfix))
            : base.Query_generates_correct_timespan_parameter_definition(fractionalSeconds, postfix);
}

public sealed class AdHocComplexTypeQueryTests(NonSharedFixture fixture)
    : AdHocComplexTypeQueryTestBase(fixture)
{
    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    [Fact(Skip = "The official test maps a SQL Server 'datetime' store type, which is outside the supported openGauss scalar mapping contract.")]
    public override Task Complex_type_equality_with_non_default_type_mapping()
        => base.Complex_type_equality_with_non_default_type_mapping();
}

public sealed class AdHocMiscellaneousQueryTests(NonSharedFixture fixture)
    : AdHocMiscellaneousQueryRelationalTestBase(fixture)
{
    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    [Theory(Skip = "The official test maps a SQL Server 'datetime' UDF store type, which is outside the supported openGauss scalar mapping contract.")]
    [InlineData(false)]
    [InlineData(true)]
    public override Task StoreType_for_UDF_used(bool async)
        => base.StoreType_for_UDF_used(async);

    protected override DbContextOptionsBuilder SetParameterizedCollectionMode(
        DbContextOptionsBuilder optionsBuilder,
        ParameterTranslationMode parameterizedCollectionMode)
    {
        var extension = optionsBuilder.Options.FindExtension<OpenGaussOptionsExtension>()
            ?? throw new InvalidOperationException("The openGauss options extension is missing.");
        extension = (OpenGaussOptionsExtension)extension.WithUseParameterizedCollectionMode(parameterizedCollectionMode);
        ((IDbContextOptionsBuilderInfrastructure)optionsBuilder).AddOrUpdateExtension(extension);
        return optionsBuilder;
    }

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

public sealed class ToSqlQueryTests(NonSharedFixture fixture)
    : ToSqlQueryTestBase(fixture)
{
    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    [Theory(Skip = "The official test uses unquoted raw SQL identifiers; PostgreSQL-compatible openGauss folds them to lowercase while EF quotes mixed-case table names.")]
    [InlineData(false)]
    [InlineData(true)]
    public override Task Entity_type_with_navigation_mapped_to_SqlQuery(bool async)
        => base.Entity_type_with_navigation_mapped_to_SqlQuery(async);
}

public sealed class OwnedEntityQueryTests(NonSharedFixture fixture)
    : OwnedEntityQueryRelationalTestBase(fixture)
{
    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    protected override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
        => base.AddOptions(builder)
            .ConfigureWarnings(warnings => warnings.Log(RelationalEventId.MultipleCollectionIncludeWarning));

    [Theory(Skip = "The EF 10.0.0 official collection projection orders owned rows only by the principal key; openGauss returns the tied rows in a different order.")]
    [InlineData(false)]
    [InlineData(true)]
    public override Task Projecting_correlated_collection_property_for_owned_entity(bool async)
        => base.Projecting_correlated_collection_property_for_owned_entity(async);
}

public sealed class SharedTypeQueryTests(NonSharedFixture fixture)
    : SharedTypeQueryRelationalTestBase(fixture)
{
    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    [Theory(Skip = "Official test is not usable on PostgreSQL-compatible identifiers (dotnet/efcore#25661): unquoted raw SQL folds to lowercase while EF quotes the table.")]
    [InlineData(false)]
    [InlineData(true)]
    public override Task Can_use_shared_type_entity_type_in_query_filter_with_from_sql(bool async)
        => base.Can_use_shared_type_entity_type_in_query_filter_with_from_sql(async);
}

public sealed class NonSharedPrimitiveCollectionsQueryTests(NonSharedFixture fixture)
    : NonSharedPrimitiveCollectionsQueryRelationalTestBase(fixture)
{
    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    [Fact(Skip = "JSON-owned collections require a provider JSON store type, which this provider does not claim.")]
    public override Task Column_collection_inside_json_owned_entity()
        => base.Column_collection_inside_json_owned_entity();

    [Fact(Skip = "openGauss/connector supports only zero-offset DateTimeOffset values for timestamp with time zone.")]
    public override Task Array_of_DateTimeOffset()
        => base.Array_of_DateTimeOffset();

    protected override DbContextOptionsBuilder SetParameterizedCollectionMode(
        DbContextOptionsBuilder optionsBuilder,
        ParameterTranslationMode parameterizedCollectionMode)
    {
        var extension = optionsBuilder.Options.FindExtension<OpenGaussOptionsExtension>()
            ?? throw new InvalidOperationException("The openGauss options extension is missing.");
        extension = (OpenGaussOptionsExtension)extension.WithUseParameterizedCollectionMode(parameterizedCollectionMode);
        ((IDbContextOptionsBuilderInfrastructure)optionsBuilder).AddOrUpdateExtension(extension);
        return optionsBuilder;
    }
}

public sealed class OperatorsQueryTests(NonSharedFixture fixture)
    : OperatorsQueryTestBase(fixture)
{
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

    [Fact(Skip = "OpenGaussConnector 0.2.0 decodes integer result columns incorrectly for multi-table nested-loop/cross joins in PG mode; direct connector reproduction is recorded in docs/opengauss-connector-issues.md.")]
    public override Task Bitwise_and_on_expression_with_like_and_null_check_being_compared_to_false()
        => base.Bitwise_and_on_expression_with_like_and_null_check_being_compared_to_false();

    [Fact(Skip = "OpenGaussConnector 0.2.0 decodes integer/long result columns incorrectly for multi-table nested-loop/cross joins in PG mode; direct connector reproduction is recorded in docs/opengauss-connector-issues.md.")]
    public override Task Complex_predicate_with_bitwise_and_modulo_and_negation()
        => base.Complex_predicate_with_bitwise_and_modulo_and_negation();

    [Fact(Skip = "OpenGaussConnector 0.2.0 decodes integer result columns incorrectly for multi-table nested-loop/cross joins in PG mode; direct connector reproduction is recorded in docs/opengauss-connector-issues.md.")]
    public override Task Or_on_two_nested_binaries_and_another_simple_comparison()
        => base.Or_on_two_nested_binaries_and_another_simple_comparison();

    [Fact(Skip = "OpenGaussConnector 0.2.0 decodes long result columns incorrectly for multi-table nested-loop/cross joins in PG mode; direct connector reproduction is recorded in docs/opengauss-connector-issues.md.")]
    public override Task Projection_with_not_and_negation_on_integer()
        => base.Projection_with_not_and_negation_on_integer();

    [Theory(Skip = "JSON scalar mapping is not supported by this provider.")]
    [InlineData(false)]
    [InlineData(true)]
    public override Task Concat_and_json_scalar(bool async)
        => base.Concat_and_json_scalar(async);
}

public sealed class EntitySplittingQueryTests(NonSharedFixture fixture)
    : EntitySplittingQueryTestBase(fixture)
{
    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    protected override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
        => base.AddOptions(builder)
            .ConfigureWarnings(warnings => warnings.Log(RelationalEventId.MultipleCollectionIncludeWarning));
}
