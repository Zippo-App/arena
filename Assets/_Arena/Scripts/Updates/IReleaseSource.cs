using System;
using System.Collections;

namespace Arena.Updates
{
    /// <summary>The place that holds the published versions.</summary>
    public interface IReleaseSource
    {
        /// <summary>Gives the text that describes the latest release, or null without an answer.</summary>
        IEnumerator FetchLatest(Action<string> answer);

        /// <summary>
        /// Writes the file on disk. Reports the bytes received so far, and stops when the report returns false.
        /// Gives true when the file is complete.
        /// </summary>
        IEnumerator Download(string url, string path, Func<long, bool> report, Action<bool> finished);
    }
}
