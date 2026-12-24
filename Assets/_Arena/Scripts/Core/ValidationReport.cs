using System.Collections.Generic;

namespace Arena.Core
{
    /// <summary>
    /// Errors are broken data and must block a build.
    /// Warnings are content that is still missing, such as models or balance values.
    /// </summary>
    public sealed class ValidationReport
    {
        private readonly List<string> _errors = new List<string>();
        private readonly List<string> _warnings = new List<string>();

        public IReadOnlyList<string> Errors => _errors;
        public IReadOnlyList<string> Warnings => _warnings;
        public bool IsValid => _errors.Count == 0;

        public void Error(string source, string message) => _errors.Add($"{source}: {message}");
        public void Warning(string source, string message) => _warnings.Add($"{source}: {message}");

        public void Require(bool condition, string source, string message)
        {
            if (!condition) Error(source, message);
        }

        public void Expect(bool condition, string source, string message)
        {
            if (!condition) Warning(source, message);
        }
    }
}
