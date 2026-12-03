using System.Collections;
using Unity.Entities;
using Unity.Collections;

namespace Unity.Entities
{
    public readonly record struct Entity(int Index);
    public readonly record struct ComponentType(Type Type, bool Excluded = false)
    {
        public static ComponentType ReadOnly<T>() => new(typeof(T));
        public static ComponentType ReadWrite<T>() => new(typeof(T));
        public static ComponentType Exclude<T>() => new(typeof(T), true);
    }
    internal sealed class BufferState<T>(Action changed)
    { internal readonly List<T> Values = new(); internal uint Version; internal void Changed() => changed(); }
    public struct DynamicBuffer<T>
    {
        private readonly BufferState<T> state;
        internal DynamicBuffer(BufferState<T> state) => this.state = state;
        public int Length => state.Values.Count;
        public T this[int i] { get => state.Values[i]; set { state.Values[i] = value; state.Changed(); } }
        public void Add(T value) { state.Values.Add(value); state.Changed(); }
        public void Clear() { state.Values.Clear(); state.Changed(); }
        public void RemoveAt(int index) { state.Values.RemoveAt(index); state.Changed(); }
    }
    public sealed class EntityManager
    {
        private readonly Dictionary<Entity, Dictionary<Type, object>> data = new();
        internal uint Version = 1;
        private int next;
        public Entity CreateEntity(params Type[] types)
        { var e = new Entity(++next); data.Add(e, types.ToDictionary(t => t, Activator.CreateInstance)); ++Version; return e; }
        public void SetComponentData<T>(Entity entity, T value) { data[entity][typeof(T)] = value; ++Version; }
        public void AddComponent<T>(Entity entity) { data[entity][typeof(T)] = default(T); ++Version; }
        public void RemoveComponent<T>(Entity entity) { data[entity].Remove(typeof(T)); ++Version; }
        public bool HasComponent<T>(Entity entity) => data.TryGetValue(entity, out var row) && row.ContainsKey(typeof(T));
        public T GetComponentData<T>(Entity entity) => (T)data[entity][typeof(T)];
        public DynamicBuffer<T> AddBuffer<T>(Entity entity)
        {
            BufferState<T> state = null;
            state = new(() => state.Version = ++Version);
            data[entity][typeof(T)] = state;
            state.Version = ++Version;
            return new(state);
        }
        public DynamicBuffer<T> GetBuffer<T>(Entity entity, bool readOnly = false) => new((BufferState<T>)data[entity][typeof(T)]);
        public bool HasBuffer<T>(Entity entity) => data.TryGetValue(entity, out var row) && row.TryGetValue(typeof(T), out var value) && value is BufferState<T>;
        internal uint BufferVersion<T>(Entity entity) => ((BufferState<T>)data[entity][typeof(T)]).Version;
        internal List<Entity> Matching(ComponentType[] components) => data.Where(pair =>
            components.All(c => pair.Value.ContainsKey(c.Type) != c.Excluded)).Select(pair => pair.Key).ToList();
        public void CompleteAllTrackedJobs() { }
    }
    public class World { public EntityManager EntityManager { get; } = new(); }
    public class EntityQuery(EntityManager manager, ComponentType[] types)
    {
        public bool IsEmptyIgnoreFilter => manager.Matching(types).Count == 0;
        public NativeArray<Entity> ToEntityArray(Allocator _) => new(manager.Matching(types));
        internal IEnumerable<ArchetypeChunk> Chunks() => manager.Matching(types).Select(e => new ArchetypeChunk(manager, e));
    }
    public struct ComponentTypeHandle<T> { }
    public struct BufferTypeHandle<T> { }
    public struct ComponentLookup<T>(EntityManager manager)
    {
        public bool HasComponent(Entity entity) => manager.HasComponent<T>(entity);
        public T this[Entity entity] => manager.GetComponentData<T>(entity);
        public void Update(SystemBase _) { }
    }
    public struct BufferLookup<T>(EntityManager manager)
    {
        public bool HasBuffer(Entity entity) => manager.HasBuffer<T>(entity);
        public DynamicBuffer<T> this[Entity entity] => manager.GetBuffer<T>(entity);
        public void Update(SystemBase _) { }
    }
    public struct BufferAccessor<T>(EntityManager manager, Entity entity)
    { public DynamicBuffer<T> this[int index] => manager.GetBuffer<T>(entity); }
    public readonly struct ArchetypeChunk(EntityManager manager, Entity entity)
    {
        public int Count => 1;
        public bool Has<T>(ref ComponentTypeHandle<T> _) => manager.HasComponent<T>(entity);
        public bool DidChange<T>(ref BufferTypeHandle<T> _, uint lastVersion) => manager.BufferVersion<T>(entity) > lastVersion;
        public BufferAccessor<T> GetBufferAccessor<T>(ref BufferTypeHandle<T> _) => new(manager, entity);
    }
    public interface IJobChunk { void Execute(in ArchetypeChunk chunk, int index, bool useMask, in Unity.Burst.Intrinsics.v128 mask); }
    public static class JobChunkExtensions
    {
        public static Unity.Jobs.JobHandle Schedule<T>(this T job, EntityQuery query, Unity.Jobs.JobHandle dependency) where T : IJobChunk =>
            new(() => { dependency.Complete(); int index = 0; foreach (var chunk in query.Chunks()) job.Execute(chunk, index++, false, default); });
    }
    public class SystemBase
    {
        public World World;
        public EntityManager EntityManager => World.EntityManager;
        public Unity.Jobs.JobHandle Dependency;
        public uint LastSystemVersion;
        private EntityQuery required;
        protected virtual void OnCreate() { }
        protected virtual void OnUpdate() { }
        protected void RequireForUpdate(EntityQuery query) => required = query;
        protected EntityQuery GetEntityQuery(params ComponentType[] types) => new(EntityManager, types);
        public ComponentLookup<T> GetComponentLookup<T>(bool isReadOnly = false) => new(EntityManager);
        public BufferLookup<T> GetBufferLookup<T>(bool isReadOnly = false) => new(EntityManager);
        protected ComponentTypeHandle<T> GetComponentTypeHandle<T>(bool readOnly = false) => new();
        protected BufferTypeHandle<T> GetBufferTypeHandle<T>(bool readOnly = false) => new();
        public void Initialize(World world) { World = world; OnCreate(); }
        public void Tick()
        {
            if (required == null || !required.IsEmptyIgnoreFilter) { OnUpdate(); Dependency.Complete(); }
            LastSystemVersion = EntityManager.Version;
        }
    }
}
namespace Unity.Jobs
{
    public struct JobHandle(Action work)
    {
        private sealed class State(Action action) { public Action Work = action; public bool Done; }
        private readonly State state = new(work);
        public void Complete() { if (state != null && !state.Done) { state.Done = true; state.Work(); } }
    }
}
namespace Unity.Burst { public class BurstCompileAttribute : Attribute { } }
namespace Unity.Burst.Intrinsics { public struct v128 { } }
namespace Unity.Collections
{
    public class ReadOnlyAttribute : Attribute { }
    public enum Allocator { Temp }
    public struct NativeArray<T>(List<T> values) : IDisposable, IEnumerable<T>
    {
        public IEnumerator<T> GetEnumerator() => values.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public void Dispose() { }
    }
}
namespace Unity.Mathematics
{
    public struct float2(float x, float y) { public float x = x, y = y; }
    public static class math
    {
        public static float select(float whenFalse, float whenTrue, bool condition) => condition ? whenTrue : whenFalse;
        public static float lerp(float a, float b, float t) => a + (b - a) * t;
        public static float remap(float a, float b, float c, float d, float value) => c + (d-c)*(value-a)/(b-a);
        public static float clamp(float value, float min, float max) => Math.Clamp(value, min, max);
        public static float max(float a, float b) => Math.Max(a, b);
    }
}
namespace Colossal.Serialization.Entities { public enum Purpose { LoadGame, NewGame } }
namespace Game
{
    public enum GameMode { Game }
    public class GameSystemBase : SystemBase
    {
        protected virtual void OnGameLoadingComplete(Colossal.Serialization.Entities.Purpose purpose, GameMode mode) { }
        public void Loaded() => OnGameLoadingComplete(Colossal.Serialization.Entities.Purpose.LoadGame, GameMode.Game);
    }
}
namespace Game.Common { public struct Deleted { } public struct Created { } public struct Updated { } }
namespace Game.Tools { public struct Temp { } }
namespace Game.Routes
{
    public struct Route { public uint m_OptionMask; }
    public enum RouteModifierType { TicketPrice, VehicleInterval }
    public struct RouteModifier { public Unity.Mathematics.float2 m_Delta; }
}
namespace Game.Prefabs
{
    public enum ModifierValueMode { Relative, Absolute, InverseRelative }
    public struct Range(float min, float max) { public float min = min, max = max; }
    public struct PolicySliderData { public Range m_Range; }
    public struct RouteOptionData { public uint m_OptionMask; }
    public struct RouteModifierData { public Game.Routes.RouteModifierType m_Type; public ModifierValueMode m_Mode; public Range m_Range; }
}
namespace Game.Policies
{
    [Flags] public enum PolicyFlags { Active = 1 }
    public struct Policy(Entity policy, PolicyFlags flags, float adjustment)
    { public Entity m_Policy = policy; public PolicyFlags m_Flags = flags; public float m_Adjustment = adjustment; }
    public class RouteModifierInitializeSystem
    {
        // Native contract double for teardown only; production route jobs are
        // exercised for all custom math and update/lifecycle checks.
        public struct RouteModifierRefreshData(SystemBase system)
        {
            public ComponentLookup<Game.Prefabs.PolicySliderData> m_PolicySliderData = system.GetComponentLookup<Game.Prefabs.PolicySliderData>();
            public ComponentLookup<Game.Prefabs.RouteOptionData> m_RouteOptionData = system.GetComponentLookup<Game.Prefabs.RouteOptionData>();
            public BufferLookup<Game.Prefabs.RouteModifierData> m_RouteModifierData = system.GetBufferLookup<Game.Prefabs.RouteModifierData>();
            public void RefreshRouteModifiers(DynamicBuffer<Game.Routes.RouteModifier> modifiers, DynamicBuffer<Policy> policies)
            {
                var bounded = new List<Policy>();
                for (int i = 0; i < policies.Length; i++)
                {
                    var policy = policies[i];
                    if (m_PolicySliderData.HasComponent(policy.m_Policy))
                    {
                        var range = m_PolicySliderData[policy.m_Policy].m_Range;
                        policy.m_Adjustment = Math.Clamp(policy.m_Adjustment, range.min, range.max);
                    }
                    bounded.Add(policy);
                }
                var manager = new EntityManager(); var entity = manager.CreateEntity();
                var buffer = manager.AddBuffer<Policy>(entity);
                foreach (var policy in bounded) buffer.Add(policy);
                new SmartTransportation.Systems.RouteModifierInitializeSystem.RouteModifierRefreshData(this).RefreshRouteModifiers(modifiers, buffer);
            }
        }
    }
}
namespace SmartTransportation { public static class Mod { public static object m_Setting = new(); } }
