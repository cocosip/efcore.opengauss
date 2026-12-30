using System;
using System.Globalization;
using System.Reflection;
using Xunit.v3;

namespace OpenGauss.EntityFrameworkCore.SpecificationTests;

[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class UseCultureAttribute : BeforeAfterTestAttribute
{
    private readonly CultureInfo _culture;
    private readonly CultureInfo _uiCulture;
    private CultureInfo? _originalCulture;
    private CultureInfo? _originalUiCulture;

    public UseCultureAttribute(string culture)
        : this(culture, culture)
    {
    }

    public UseCultureAttribute(string culture, string uiCulture)
    {
        _culture = new CultureInfo(culture);
        _uiCulture = new CultureInfo(uiCulture);
    }

    public override void Before(MethodInfo testMethod, IXunitTest test)
    {
        _originalCulture = CultureInfo.CurrentCulture;
        _originalUiCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentCulture = _culture;
        CultureInfo.CurrentUICulture = _uiCulture;
    }

    public override void After(MethodInfo testMethod, IXunitTest test)
    {
        CultureInfo.CurrentCulture = _originalCulture ?? CultureInfo.CurrentCulture;
        CultureInfo.CurrentUICulture = _originalUiCulture ?? CultureInfo.CurrentUICulture;
    }
}
