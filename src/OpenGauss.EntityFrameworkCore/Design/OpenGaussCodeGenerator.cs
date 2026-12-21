using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Scaffolding;
using OpenGauss.EntityFrameworkCore.Infrastructure;
using OpenGaussConnector;

namespace OpenGauss.EntityFrameworkCore.Design
{
    internal sealed class OpenGaussCodeGenerator : ProviderCodeGenerator
    {
        private static readonly MethodInfo UseOpenGaussMethod
            = typeof(OpenGaussDbContextOptionsBuilderExtensions).GetRuntimeMethod(
                nameof(OpenGaussDbContextOptionsBuilderExtensions.UseOpenGauss),
                [typeof(DbContextOptionsBuilder), typeof(string), typeof(Action<OpenGaussDbContextOptionsBuilder>)])!;

        private static readonly MethodInfo CompatibilityModeMethod
            = typeof(OpenGaussDbContextOptionsBuilder).GetRuntimeMethod(
                nameof(OpenGaussDbContextOptionsBuilder.CompatibilityMode),
                [typeof(OpenGaussCompatibilityMode)])!;

        public OpenGaussCodeGenerator(ProviderCodeGeneratorDependencies dependencies)
            : base(dependencies)
        {
        }

        public override MethodCallCodeFragment GenerateUseProvider(
            string connectionString,
            MethodCallCodeFragment? providerOptions)
        {
            var builder = new OpenGaussConnectionStringBuilder(connectionString);
            var mode = builder.CompatibilityMode;
            if (mode == OpenGaussCompatibilityMode.Auto)
            {
                return providerOptions is null
                    ? new MethodCallCodeFragment(UseOpenGaussMethod, connectionString)
                    : new MethodCallCodeFragment(
                        UseOpenGaussMethod,
                        connectionString,
                        new NestedClosureCodeFragment("options", providerOptions));
            }

            var modeCall = new MethodCallCodeFragment(CompatibilityModeMethod, mode);
            if (providerOptions is not null)
            {
                modeCall = modeCall.Chain(providerOptions);
            }

            return new MethodCallCodeFragment(
                UseOpenGaussMethod,
                connectionString,
                new NestedClosureCodeFragment("options", modeCall));
        }
    }
}
