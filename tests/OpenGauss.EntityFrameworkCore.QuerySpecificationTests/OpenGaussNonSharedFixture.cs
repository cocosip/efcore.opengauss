using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace OpenGauss.EntityFrameworkCore.QuerySpecificationTests;

public sealed class OpenGaussNonSharedFixture : NonSharedFixture, IAsyncLifetime
{
    ValueTask IAsyncLifetime.InitializeAsync() => new(base.InitializeAsync());

    ValueTask IAsyncDisposable.DisposeAsync() => new(base.DisposeAsync());
}
