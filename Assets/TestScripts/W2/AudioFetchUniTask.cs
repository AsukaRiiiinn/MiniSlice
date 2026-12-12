using Cysharp.Threading.Tasks;
using System;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;

namespace MiniSlice.TestScripts.W2
{
    /// <summary>
    /// 版本 C：UniTask。
    /// 特点：进度、取消、异常，一行 ToUniTask 全都有；这是它存在的实际理由。
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class AudioFetchUniTask : MonoBehaviour
    {
        [SerializeField] private string _url = "";
        [SerializeField] private AudioType _audioType = AudioType.MPEG;
        [SerializeField] private bool _streamAudio;
        [SerializeField] private bool _logProgress = true;

        private AudioSource _audioSource;
        private UnityWebRequest _request;
        private CancellationTokenSource _cts;

        private void Awake() => _audioSource = GetComponent<AudioSource>();

        [ContextMenu("播放（UniTask）")]
        public void Play()
        {
            PlayAsync().Forget();   // UniTaskVoid：用 Forget 显式忽略，避免 CS4014
        }

        [ContextMenu("取消")]
        public void Cancel()
        {
            _cts?.Cancel();
            Debug.Log("[UniTask] 请求取消", this);
        }

        private async UniTaskVoid PlayAsync()
        {
            if (string.IsNullOrWhiteSpace(_url))
            {
                Debug.LogError("[UniTask] _url 为空", this);
                return;
            }

            _cts?.Dispose();
            _cts = new CancellationTokenSource();

            _request?.Dispose();
            // Unity 6 的 GetAudioClip 只有两参版本，流式播放改用 DownloadHandlerAudioClip.streamAudio
            DownloadHandlerAudioClip handler = new DownloadHandlerAudioClip(_url, _audioType) { streamAudio = _streamAudio };
            _request = new UnityWebRequest(_url, UnityWebRequest.kHttpVerbGET, handler, null);

            try
            {
                // ① 进度 + 取消 + 异常，一行
                await _request.SendWebRequest().ToUniTask(
                    progress: _logProgress
                        ? Progress.Create<float>(p => Debug.Log($"[UniTask] 进度 {p:P0}"))
                        : null,
                    cancellationToken: _cts.Token);
            }
            catch (OperationCanceledException)
            {
                _request.Abort();
                Debug.Log("[UniTask] 已取消", this);
                return;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[UniTask] 异常：{ex.Message}", this);
                return;
            }

            if (_request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"[UniTask] 失败：{_request.error}", this);
                return;
            }

            AudioClip clip = DownloadHandlerAudioClip.GetContent(_request);
            if (clip == null)
            {
                Debug.LogError("[UniTask] 解码失败，检查 _audioType 是否和文件格式匹配", this);
                return;
            }

            _audioSource.clip = clip;
            _audioSource.Play();
            Debug.Log($"[UniTask] 开始播放，时长 {clip.length:F1}s", this);
        }
    }
}
