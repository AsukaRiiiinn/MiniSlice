using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace MiniSlice.TestScripts.W2
{
    /// <summary>
    /// 版本 B：Task。
    /// 特点：UnityWebRequestAsyncOperation 不是 Task，必须用 TaskCompletionSource 桥接；
    ///       取消要把 Abort 翻译成 TrySetCanceled，否则 await 处不会抛。
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class AudioFetchTask : MonoBehaviour
    {
        [SerializeField] private string _url = "";
        [SerializeField] private AudioType _audioType = AudioType.MPEG;
        [SerializeField] private bool _streamAudio;

        private AudioSource _audioSource;
        private UnityWebRequest _request;
        private CancellationTokenSource _cts;

        private void Awake() => _audioSource = GetComponent<AudioSource>();

        [ContextMenu("播放（Task）")]
        public void Play()
        {
            // 丢弃 Task 是安全的：PlayAsync 内部已经把所有异常都 catch 掉了
            _ = PlayAsync();
        }

        [ContextMenu("取消")]
        public void Cancel()
        {
            _cts?.Cancel();
            Debug.Log("[Task] 请求取消", this);
        }

        private async Task PlayAsync()
        {
            if (string.IsNullOrWhiteSpace(_url))
            {
                Debug.LogError("[Task] _url 为空", this);
                return;
            }

            _cts?.Dispose();
            _cts = new CancellationTokenSource();

            _request?.Dispose();
            // Unity 6 的 GetAudioClip 只有两参版本，流式播放改用 DownloadHandlerAudioClip.streamAudio
            DownloadHandlerAudioClip handler = new DownloadHandlerAudioClip(_url, _audioType) { streamAudio = _streamAudio };
            _request = new UnityWebRequest(_url, UnityWebRequest.kHttpVerbGET, handler, null);

            TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();
            UnityWebRequestAsyncOperation op = _request.SendWebRequest();

            // ① 桥接：AsyncOperation 完成时，把结果塞进 TCS
            op.completed += _ =>
            {
                if (_cts.IsCancellationRequested) tcs.TrySetCanceled();
                else tcs.TrySetResult(true);
            };

            // ② 取消：token 触发时真的中断请求
            using (_cts.Token.Register(() => _request.Abort()))
            {
                try
                {
                    await tcs.Task;   // 完成后由 SynchronizationContext 拉回主线程
                }
                catch (OperationCanceledException)
                {
                    Debug.Log("[Task] 已取消", this);
                    return;
                }
            }

            if (_request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"[Task] 失败：{_request.error}", this);
                return;
            }

            AudioClip clip = DownloadHandlerAudioClip.GetContent(_request);
            if (clip == null)
            {
                Debug.LogError("[Task] 解码失败，检查 _audioType 是否和文件格式匹配", this);
                return;
            }

            _audioSource.clip = clip;
            _audioSource.Play();
            Debug.Log($"[Task] 开始播放，时长 {clip.length:F1}s", this);
        }
    }
}
