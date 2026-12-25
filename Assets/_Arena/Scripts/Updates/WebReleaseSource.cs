using System;
using System.Collections;
using Arena.Data;
using UnityEngine;
using UnityEngine.Networking;

namespace Arena.Updates
{
    public sealed class WebReleaseSource : IReleaseSource
    {
        private readonly UpdateData _data;

        public WebReleaseSource(UpdateData data) => _data = data;

        public IEnumerator FetchLatest(Action<string> answer)
        {
            using (UnityWebRequest request = UnityWebRequest.Get(_data.LatestReleaseUrl))
            {
                request.timeout = _data.CheckSeconds;
                request.SetRequestHeader("Accept", "application/vnd.github+json");
                yield return request.SendWebRequest();
                bool isAnswered = request.result == UnityWebRequest.Result.Success;
                if (!isAnswered) Debug.Log($"[Arena] Aggiornamenti non controllati: {request.error}");
                answer(isAnswered ? request.downloadHandler.text : null);
            }
        }

        public IEnumerator Download(string url, string path, Func<long, bool> report, Action<bool> finished)
        {
            using (var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET))
            {
                request.downloadHandler = new DownloadHandlerFile(path) { removeFileOnAbort = true };
                request.SendWebRequest();

                // No limit on the whole time, because it depends on the connection: only on the silence.
                long received = 0;
                float lastArrival = Time.realtimeSinceStartup;
                while (!request.isDone)
                {
                    long now = (long)request.downloadedBytes;
                    if (now != received) lastArrival = Time.realtimeSinceStartup;
                    received = now;
                    bool isStalled = Time.realtimeSinceStartup - lastArrival > _data.StallSeconds;
                    if (!report(received) || isStalled)
                    {
                        request.Abort();
                        finished(false);
                        yield break;
                    }
                    yield return null;
                }

                bool isComplete = request.result == UnityWebRequest.Result.Success;
                if (!isComplete) Debug.LogWarning($"[Arena] Scaricamento dell'aggiornamento interrotto: {request.error}");
                finished(isComplete);
            }
        }
    }
}
