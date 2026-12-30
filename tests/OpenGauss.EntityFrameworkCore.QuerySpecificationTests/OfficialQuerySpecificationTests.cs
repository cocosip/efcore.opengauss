using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestUtilities;
using OpenGauss.EntityFrameworkCore.Internal;

namespace OpenGauss.EntityFrameworkCore.QuerySpecificationTests;

public sealed partial class NonSharedPrimitiveCollectionsQueryTests
    : NonSharedPrimitiveCollectionsQueryRelationalTestBase, IAsyncLifetime
{
    ValueTask IAsyncLifetime.InitializeAsync() => new(base.InitializeAsync());

    ValueTask IAsyncDisposable.DisposeAsync() => new(base.DisposeAsync());

    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;

    [Fact(Skip = "Provider intentionally supports JSON-backed jagged arrays (MAP-08); the official test asserts int[][] is unmapped.")]
    public override Task Array_of_array_is_not_supported()
        => base.Array_of_array_is_not_supported();

    [Fact(Skip = "Provider intentionally supports rectangular rank-2 arrays (MAP-07); the official test asserts multidimensional arrays are unsupported.")]
    public override Task Multidimensional_array_is_not_supported()
        => base.Multidimensional_array_is_not_supported();
}

public sealed partial class OperatorsQueryTests
    : OperatorsQueryTestBase, IAsyncLifetime
{
    ValueTask IAsyncLifetime.InitializeAsync() => new(base.InitializeAsync());

    ValueTask IAsyncDisposable.DisposeAsync() => new(base.DisposeAsync());

    protected override ITestStoreFactory TestStoreFactory => OpenGaussTestStoreFactory.Instance;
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

    [Theory(Skip = "The EF 8 official collection projection orders owned rows only by the principal key; openGauss returns the tied rows in a different order.")]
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
