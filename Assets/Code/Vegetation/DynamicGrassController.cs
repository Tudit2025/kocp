using System;
using UnityEngine;

namespace Kocp.Vegetation
{
    /// <summary>One controller per grass group. Uploads up to 64 actors once per frame, never edits mesh vertices.</summary>
    [DefaultExecutionOrder(1100)]
    public sealed class DynamicGrassController : MonoBehaviour, IGrassInteractionSink
    {
        [SerializeField] Material materialTemplate;
        [SerializeField] MeshRenderer[] targets = Array.Empty<MeshRenderer>();
        [SerializeField] GrassWindState wind = GrassWindState.Default;
        public bool AutomaticUpdate = true;
        readonly GrassInteractionModel model = new GrassInteractionModel();
        readonly Vector4[] positions = new Vector4[GrassInteractionModel.Capacity], motions = new Vector4[GrassInteractionModel.Capacity];
        Material runtimeMaterial;
        Material[] previousMaterials;
        IGrassEventSource source;
        GrassBusConnection connection;
        float clock;
        static readonly int ActorsId = Shader.PropertyToID("_GrassActors"), MotionsId = Shader.PropertyToID("_GrassActorMotion"),
            WindId = Shader.PropertyToID("_GrassWind"), GustId = Shader.PropertyToID("_GrassGust"), ClockId = Shader.PropertyToID("_GrassClock");
        public int ActiveInteractorCount => model.Count;
        public int RejectedUpdates { get; private set; }
        public Material RuntimeMaterial => runtimeMaterial;

        public void Configure(Material template, MeshRenderer[] renderers)
        {
            if (!template || template.shader.name != "KOCP/Vegetation/DynamicGrass")
                throw new ArgumentException("Assign the dynamic grass material.");
            if (renderers == null) throw new ArgumentNullException(nameof(renderers));
            foreach (var renderer in renderers)
                if (!renderer || renderer.sharedMaterials.Length != 1) throw new ArgumentException("Grass renderers must have exactly one material slot.");
            ReleaseMaterial(); materialTemplate = template; targets = (MeshRenderer[])renderers.Clone();
        }
        public void Bind(IGrassEventSource eventSource)
        {
            connection?.Dispose(); connection = null;
            model.Clear(); source = eventSource;
            if (isActiveAndEnabled && source != null) connection = new GrassBusConnection(source, this);
        }
        public bool UpsertInteractor(GrassInteractorState state)
        {
            bool accepted = isActiveAndEnabled && model.Upsert(state);
            if (!accepted) RejectedUpdates++;
            return accepted;
        }
        public void RemoveInteractor(int id) => model.Remove(id);
        public bool SetWind(GrassWindState value)
        {
            if (!value.IsValid) return false;
            wind = value; return true;
        }
        void OnEnable()
        {
            if (source != null && connection == null) connection = new GrassBusConnection(source, this);
        }
        void LateUpdate() { if (AutomaticUpdate) Tick(Time.deltaTime); }
        public void Tick(float dt)
        {
            if (!isActiveAndEnabled) return;
            if (!float.IsFinite(dt) || dt < 0) throw new ArgumentOutOfRangeException(nameof(dt));
            if (!runtimeMaterial)
            {
                if (!materialTemplate) return;
                runtimeMaterial = new Material(materialTemplate) { name = materialTemplate.name + " (runtime)", hideFlags = HideFlags.HideAndDontSave };
                previousMaterials = new Material[targets.Length];
                for (int i = 0; i < targets.Length; i++) if (targets[i])
                { previousMaterials[i] = targets[i].sharedMaterial; targets[i].sharedMaterial = runtimeMaterial; }
            }
            model.Advance(dt); clock += dt;
            // TODO(GRASS_BLOCK_INTERACTION): 后续在上传前按草地区块筛选影响体，
            // 输出每区块的紧凑列表与有效数量，Shader 只遍历该区块的列表。
            // 使用影响半径与高度容差判交；跨边界影响体应同时覆盖相邻区块，保留离区淡出。
            // 当前只跳过末尾空槽，仍支持 64 个实体；targets 尚无空间区块过滤。
            int actorCount = model.WriteGpuData(positions, motions);
            Vector2 direction = wind.Direction.sqrMagnitude > 1e-8f ? wind.Direction.normalized : Vector2.right;
            runtimeMaterial.SetVectorArray(ActorsId, positions);
            runtimeMaterial.SetVectorArray(MotionsId, motions);
            runtimeMaterial.SetInt("_GrassActorCount", actorCount);
            runtimeMaterial.SetVector(WindId, new Vector4(direction.x, direction.y, wind.Amplitude, wind.Frequency));
            runtimeMaterial.SetFloat(GustId, wind.Gust);
            runtimeMaterial.SetFloat(ClockId, clock);
        }
        public void ResetSimulation() { model.Clear(); clock = 0; RejectedUpdates = 0; }
        void OnDisable() => ReleaseResources();
        /// <summary>Also call explicitly after manual editor captures, which do not run MonoBehaviour callbacks.</summary>
        public void ReleaseResources()
        {
            connection?.Dispose(); connection = null; model.Clear(); clock = 0;
            ReleaseMaterial();
        }
        void ReleaseMaterial()
        {
            if (!runtimeMaterial) return;
            for (int i = 0; i < targets.Length; i++)
                if (targets[i] && targets[i].sharedMaterial == runtimeMaterial && previousMaterials != null)
                    targets[i].sharedMaterial = previousMaterials[i];
            if (Application.isPlaying) Destroy(runtimeMaterial); else DestroyImmediate(runtimeMaterial);
            runtimeMaterial = null; previousMaterials = null;
        }
    }
}
