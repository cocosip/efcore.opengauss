using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.Extensions.DependencyInjection;
using OpenGaussConnector;
using OpenGauss.EntityFrameworkCore.Design;

namespace OpenGauss.EntityFrameworkCore.UnitTests
{
    public sealed class CompiledModelGenerationTests
    {
        [Fact]
        public void Compiled_model_code_generator_is_registered_for_provider_models()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddEntityFrameworkDesignTimeServices();
            new OpenGaussDesignTimeServices().ConfigureDesignTimeServices(services);
            using var provider = services.BuildServiceProvider();

            var generator = provider.GetService<ICompiledModelCodeGeneratorSelector>();
            Assert.NotNull(generator);

            using var context = new TestContext(OpenGaussCompatibilityMode.PG);
            var model = context.GetService<IDesignTimeModel>().Model;
            var codeGenerator = generator!.Select(new CompiledModelCodeGenerationOptions
            {
                ModelNamespace = "OpenGauss.Compiled",
                ContextType = typeof(TestContext),
                Language = "C#",
                UseNullableReferenceTypes = true
            });
            Assert.NotNull(codeGenerator);

            var files = codeGenerator!.GenerateModel(model, new CompiledModelCodeGenerationOptions
            {
                ModelNamespace = "OpenGauss.Compiled",
                ContextType = typeof(TestContext),
                Language = "C#",
                UseNullableReferenceTypes = true
            });
            Assert.NotEmpty(files);
            Assert.Contains(files, file => file.Code.Contains("OpenGauss", StringComparison.Ordinal));

            var platformReferences = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
                .Split(Path.PathSeparator)
                .Where(path => path.Length > 0)
                .Select(path => MetadataReference.CreateFromFile(path))
                .ToList();
            var syntaxTrees = files
                .Select(file => CSharpSyntaxTree.ParseText(
                    file.Code,
                    new CSharpParseOptions(LanguageVersion.Latest)))
                .ToList();
            var compilation = CSharpCompilation.Create(
                "OpenGauss.CompiledModelTest",
                syntaxTrees,
                platformReferences,
                new CSharpCompilationOptions(
                    OutputKind.DynamicallyLinkedLibrary,
                    nullableContextOptions: NullableContextOptions.Disable));
            using var image = new MemoryStream();
            var emitResult = compilation.Emit(
                image,
                cancellationToken: Xunit.TestContext.Current.CancellationToken);
            Assert.True(
                emitResult.Success,
                string.Join(
                    Environment.NewLine,
                    emitResult.Diagnostics
                        .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                        .Select(diagnostic => diagnostic.ToString())));

            image.Position = 0;
            var assembly = AssemblyLoadContext.Default.LoadFromStream(image);
            var modelType = assembly.GetType("OpenGauss.Compiled.TestContextModel")!;
            var compiledModel = (IModel)modelType
                .GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)!
                .GetValue(null)!;
            var idProperty = compiledModel.FindEntityType(typeof(Blog))!
                .FindProperty(nameof(Blog.Id))!;
            Assert.Equal(
                "SerialColumn",
                idProperty.FindAnnotation("OpenGauss:ValueGenerationStrategy")?.Value);

            var options = new DbContextOptionsBuilder()
                .UseOpenGauss(
                    TestContext.ConnectionString(OpenGaussCompatibilityMode.PG),
                    builder => builder.CompatibilityMode(OpenGaussCompatibilityMode.PG))
                .UseModel(compiledModel)
                .Options;
            using var runtimeContext = new DbContext(options);
            var query = runtimeContext.Set<Blog>()
                .Where(blog => blog.Name.Contains("x"))
                .ToQueryString();
            Assert.Contains("FROM \"Blogs\"", query, StringComparison.Ordinal);
        }
    }
}
