using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace MiniSlice.TestScripts.W2
{
    /// <summary>
    /// 版本 A：协程。
    /// 特点：进度只能自己 while 轮询；取消要 StopAllCoroutines + Abort 两件事；没有返回值。
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class AudioFetchCoroutine : MonoBehaviour
    {
        [SerializeField] private string _url = "";
        [SerializeField] private AudioType _audioType = AudioType.MPEG;
        [SerializeField] private bool _streamAudio;
        [SerializeField] private bool _logProgress = true;

        private AudioSource _audioSource;
        private UnityWebRequest _request;

        private void Awake() => _audioSource = GetComponent<AudioSource>();

        [ContextMenu("播放（协程）")]
        public void Play()
        {
            StopAllCoroutines();
            StartCoroutine(PlayRoutine());
        }

        [ContextMenu("取消")]
        public void Cancel()
        {
            StopAllCoroutines();
            _request?.Abort();
            _request?.Dispose();
            _request = null;
            Debug.Log("[协程] 已取消", this);
        }

        private IEnumerator PlayRoutine()
        {
            if (string.IsNullOrWhiteSpace(_url))
            {
                Debug.LogError("[协程] _url 为空", this);
                yield break;
            }

            _request?.Dispose();
            // Unity 6 的 GetAudioClip 只有两参版本，流式播放改用 DownloadHandlerAudioClip.streamAudio
            DownloadHandlerAudioClip handler = new DownloadHandlerAudioClip(_url, _audioType)
            {
                streamAudio = _streamAudio
            };
            _request = new UnityWebRequest(_url, UnityWebRequest.kHttpVerbGET, handler, null);

            UnityWebRequestAsyncOperation op = _request.SendWebRequest();

            // ① 协程没有进度回调，必须每帧自己查
            while (!op.isDone)
            {
                if (_logProgress) Debug.Log($"[协程] 进度 {_request.downloadProgress:P0}");
                yield return null;
            }

            if (_request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"[协程] 失败：{_request.error}", this);
                yield break;
            }

            AudioClip clip = DownloadHandlerAudioClip.GetContent(_request);
            if (clip == null)
            {
                Debug.LogError("[协程] 解码失败，检查 _audioType 是否和文件格式匹配", this);
                yield break;
            }

            _audioSource.clip = clip;
            _audioSource.Play();
            Debug.Log($"[协程] 开始播放，时长 {clip.length:F1}s", this);

            // 注意：这里不 Dispose。提前释放可能让 AudioClip 失效（表现为"没声音"）
        }
    }
}
