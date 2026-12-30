using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ModelBuilding;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace OpenGauss.EntityFrameworkCore.SpecificationTests
{
    public sealed class OpenGaussRelationalModelBuilderFixture : RelationalModelBuilderTest.RelationalModelBuilderFixture
    {
        public override TestHelpers TestHelpers => new OpenGaussTestHelpers();
    }

    public sealed partial class RelationalModelBuilderSpecTests
        : RelationalModelBuilderTest.RelationalManyToManyTestBase,
          IClassFixture<OpenGaussRelationalModelBuilderFixture>
    {
        public RelationalModelBuilderSpecTests(OpenGaussRelationalModelBuilderFixture fixture)
            : base(fixture)
        {
        }

        protected override ModelBuilderTest.TestModelBuilder CreateModelBuilder(
            Action<ModelConfigurationBuilder>? configure = null)
            => new ModelBuilderTest.GenericTestModelBuilder(Fixture, configure);

    }

    public sealed partial class RelationalNonRelationshipSpecTests
        : RelationalModelBuilderTest.RelationalNonRelationshipTestBase,
          IClassFixture<OpenGaussRelationalModelBuilderFixture>
    {
        public RelationalNonRelationshipSpecTests(OpenGaussRelationalModelBuilderFixture fixture)
            : base(fixture)
        {
        }

        protected override ModelBuilderTest.TestModelBuilder CreateModelBuilder(
            Action<ModelConfigurationBuilder>? configure = null)
            => new ModelBuilderTest.GenericTestModelBuilder(Fixture, configure);

        [Fact(Skip = "openGauss has no rowversion column type; IsRowVersion mapping is intentionally unsupported.")]
        public override void Properties_can_set_row_version()
            => base.Properties_can_set_row_version();

        [Fact(Skip = "Official test assigns DateTime element precision 12; openGauss temporal precision is 0..6.")]
        public override void Element_types_can_have_precision_and_scale()
            => base.Element_types_can_have_precision_and_scale();
    }

    public sealed partial class RelationalOneToManySpecTests
        : RelationalModelBuilderTest.RelationalOneToManyTestBase,
          IClassFixture<OpenGaussRelationalModelBuilderFixture>
    {
        public RelationalOneToManySpecTests(OpenGaussRelationalModelBuilderFixture fixture)
            : base(fixture)
        {
        }

        protected override ModelBuilderTest.TestModelBuilder CreateModelBuilder(
            Action<ModelConfigurationBuilder>? configure = null)
            => new ModelBuilderTest.GenericTestModelBuilder(Fixture, configure);
    }

    public sealed partial class RelationalManyToOneSpecTests
        : RelationalModelBuilderTest.RelationalManyToOneTestBase,
          IClassFixture<OpenGaussRelationalModelBuilderFixture>
    {
        public RelationalManyToOneSpecTests(OpenGaussRelationalModelBuilderFixture fixture)
            : base(fixture)
        {
        }

        protected override ModelBuilderTest.TestModelBuilder CreateModelBuilder(
            Action<ModelConfigurationBuilder>? configure = null)
            => new ModelBuilderTest.GenericTestModelBuilder(Fixture, configure);
    }

    public sealed partial class RelationalOneToOneSpecTests
        : RelationalModelBuilderTest.RelationalOneToOneTestBase,
          IClassFixture<OpenGaussRelationalModelBuilderFixture>
    {
        public RelationalOneToOneSpecTests(OpenGaussRelationalModelBuilderFixture fixture)
            : base(fixture)
        {
        }

        protected override ModelBuilderTest.TestModelBuilder CreateModelBuilder(
            Action<ModelConfigurationBuilder>? configure = null)
            => new ModelBuilderTest.GenericTestModelBuilder(Fixture, configure);
    }

    public sealed partial class RelationalInheritanceSpecTests
        : RelationalModelBuilderTest.RelationalInheritanceTestBase,
          IClassFixture<OpenGaussRelationalModelBuilderFixture>
    {
        public RelationalInheritanceSpecTests(OpenGaussRelationalModelBuilderFixture fixture)
            : base(fixture)
        {
        }

        protected override ModelBuilderTest.TestModelBuilder CreateModelBuilder(
            Action<ModelConfigurationBuilder>? configure = null)
            => new ModelBuilderTest.GenericTestModelBuilder(Fixture, configure);
    }

    public sealed partial class RelationalOwnedTypesSpecTests
        : RelationalModelBuilderTest.RelationalOwnedTypesTestBase,
          IClassFixture<OpenGaussRelationalModelBuilderFixture>
    {
        public RelationalOwnedTypesSpecTests(OpenGaussRelationalModelBuilderFixture fixture)
            : base(fixture)
        {
        }

        protected override ModelBuilderTest.TestModelBuilder CreateModelBuilder(
            Action<ModelConfigurationBuilder>? configure = null)
            => new ModelBuilderTest.GenericTestModelBuilder(Fixture, configure);
    }
}
