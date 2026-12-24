namespace OpenGauss.EntityFrameworkCore.Metadata
{
    internal static class OpenGaussAnnotationNames
    {
        public const string Prefix = "OpenGauss:";
        public const string ValueGenerationStrategy = Prefix + "ValueGenerationStrategy";
        public const string HiLoSequenceName = Prefix + "HiLoSequenceName";
        public const string HiLoSequenceSchema = Prefix + "HiLoSequenceSchema";
    }
}
