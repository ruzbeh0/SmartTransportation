using Colossal.Serialization.Entities;
using Game;
using Game.Common;
using Game.Policies;
using Game.Routes;
using Game.Tools;
using Unity.Burst;
using Unity.Burst.Intrinsics;
using Unity.Collections;
using Unity.Entities;

namespace SmartTransportation.Systems
{
    // Run after vanilla policy processing. Reapply only the mod's deliberate
    // route-slider extrapolation to the accepted final policies.
    public partial class ModifiedSystem : GameSystemBase
    {
        private EntityQuery m_Routes;
        private RouteModifierInitializeSystem.RouteModifierRefreshData m_RefreshData;
        private bool m_RefreshAll;

        protected override void OnCreate()
        {
            base.OnCreate();
            m_Routes = GetEntityQuery(ComponentType.ReadOnly<Route>(),
                ComponentType.ReadOnly<Policy>(), ComponentType.ReadWrite<RouteModifier>(),
                ComponentType.Exclude<Deleted>(), ComponentType.Exclude<Temp>());
            m_RefreshData = new RouteModifierInitializeSystem.RouteModifierRefreshData(this);
            m_RefreshAll = true;
            RequireForUpdate(m_Routes);
        }

        protected override void OnGameLoadingComplete(Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);
            m_RefreshAll = true;
        }

        internal void RequestRefresh() => m_RefreshAll = true;

        protected override void OnUpdate()
        {
            if (Mod.m_Setting == null) return;
            m_RefreshData.Update(this);
            Dependency = new RefreshRoutePoliciesJob
            {
                RefreshData = m_RefreshData,
                PolicyType = GetBufferTypeHandle<Policy>(true),
                ModifierType = GetBufferTypeHandle<RouteModifier>(),
                CreatedType = GetComponentTypeHandle<Created>(true),
                UpdatedType = GetComponentTypeHandle<Updated>(true),
                LastVersion = LastSystemVersion,
                RefreshAll = m_RefreshAll
            }.Schedule(m_Routes, Dependency);
            m_RefreshAll = false;
        }

        internal void RestoreVanillaModifiers()
        {
            // Teardown is rare. Complete all readers before replacing shared buffers.
            EntityManager.CompleteAllTrackedJobs();
            var vanilla = new Game.Policies.RouteModifierInitializeSystem.RouteModifierRefreshData(this);
            using (var routes = m_Routes.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity entity in routes)
                {
                    var policies = EntityManager.GetBuffer<Policy>(entity, true);
                    if (policies.Length != 0)
                        vanilla.RefreshRouteModifiers(EntityManager.GetBuffer<RouteModifier>(entity), policies);
                }
            }
            m_RefreshAll = true;
        }

        [BurstCompile]
        private struct RefreshRoutePoliciesJob : IJobChunk
        {
            [ReadOnly] public RouteModifierInitializeSystem.RouteModifierRefreshData RefreshData;
            [ReadOnly] public BufferTypeHandle<Policy> PolicyType;
            public BufferTypeHandle<RouteModifier> ModifierType;
            [ReadOnly] public ComponentTypeHandle<Created> CreatedType;
            [ReadOnly] public ComponentTypeHandle<Updated> UpdatedType;
            public uint LastVersion;
            public bool RefreshAll;

            public void Execute(in ArchetypeChunk chunk, int unfilteredChunkIndex,
                bool useEnabledMask, in v128 chunkEnabledMask)
            {
                if (!RefreshAll && !chunk.Has(ref CreatedType) && !chunk.Has(ref UpdatedType) &&
                    !chunk.DidChange(ref PolicyType, LastVersion)) return;

                var policies = chunk.GetBufferAccessor(ref PolicyType);
                var modifiers = chunk.GetBufferAccessor(ref ModifierType);
                for (int i = 0; i < chunk.Count; i++)
                {
                    // Vanilla already clears effects when the final policy is
                    // removed. Preserve unrelated empty-policy route buffers.
                    if (policies[i].Length != 0)
                        RefreshData.RefreshRouteModifiers(modifiers[i], policies[i]);
                }
            }
        }
    }
}
