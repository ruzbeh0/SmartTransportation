using System;
using Game.Policies;
using Game.Prefabs;
using Game.Routes;
using Unity.Entities;
using Unity.Mathematics;

namespace SmartTransportation.Systems
{
    // Route-only policy math. Vanilla owns policy validation and all other scopes.
    public static class RouteModifierInitializeSystem
    {
        public struct RouteModifierRefreshData
        {
            public ComponentLookup<PolicySliderData> m_PolicySliderData;

            public ComponentLookup<RouteOptionData> m_RouteOptionData;

            public BufferLookup<RouteModifierData> m_RouteModifierData;

            public RouteModifierRefreshData(SystemBase system)
            {
                m_PolicySliderData = system.GetComponentLookup<PolicySliderData>(isReadOnly: true);
                m_RouteOptionData = system.GetComponentLookup<RouteOptionData>(isReadOnly: true);
                m_RouteModifierData = system.GetBufferLookup<RouteModifierData>(isReadOnly: true);
            }

            public RouteModifierRefreshData(Game.Policies.RouteModifierInitializeSystem.RouteModifierRefreshData data)
            {
                m_PolicySliderData = data.m_PolicySliderData;
                m_RouteOptionData = data.m_RouteOptionData;
                m_RouteModifierData = data.m_RouteModifierData;
            }

            public void Update(SystemBase system)
            {
                m_PolicySliderData.Update(system);
                m_RouteOptionData.Update(system);
                m_RouteModifierData.Update(system);
            }

            public void RefreshRouteOptions(ref Route route, DynamicBuffer<Policy> policies)
            {
                route.m_OptionMask = 0u;
                for (int i = 0; i < policies.Length; i++)
                {
                    Policy policy = policies[i];
                    if ((policy.m_Flags & PolicyFlags.Active) != 0 && m_RouteOptionData.HasComponent(policy.m_Policy))
                    {
                        RouteOptionData routeOptionData = m_RouteOptionData[policy.m_Policy];
                        route.m_OptionMask |= routeOptionData.m_OptionMask;
                    }
                }
            }

            public void RefreshRouteModifiers(DynamicBuffer<RouteModifier> modifiers, DynamicBuffer<Policy> policies)
            {
                modifiers.Clear();
                for (int i = 0; i < policies.Length; i++)
                {
                    Policy policy = policies[i];
                    if ((policy.m_Flags & PolicyFlags.Active) != 0 && m_RouteModifierData.HasBuffer(policy.m_Policy))
                    {
                        DynamicBuffer<RouteModifierData> dynamicBuffer = m_RouteModifierData[policy.m_Policy];
                        for (int j = 0; j < dynamicBuffer.Length; j++)
                        {
                            RouteModifierData modifierData = dynamicBuffer[j];
                            float modifierDelta = GetModifierDelta(modifierData, policy.m_Adjustment, policy.m_Policy, m_PolicySliderData);
                            AddModifier(modifiers, modifierData, modifierDelta);
                        }
                    }
                }
            }

            public static float GetModifierDelta(RouteModifierData modifierData, float policyAdjustment, Entity policy, ComponentLookup<PolicySliderData> policySliderData)
            {
                if (policySliderData.HasComponent(policy))
                {
                    PolicySliderData policySliderData2 = policySliderData[policy];
                    float a = (policyAdjustment - policySliderData2.m_Range.min) / (policySliderData2.m_Range.max - policySliderData2.m_Range.min);
                    a = math.select(a, 0f, policySliderData2.m_Range.min == policySliderData2.m_Range.max);
                    return math.lerp(modifierData.m_Range.min, modifierData.m_Range.max, a);
                }
                return modifierData.m_Range.min;
            }

            public static float GetPolicyAdjustmentFromModifierDelta(RouteModifierData modifierData, float modifierDelta, PolicySliderData sliderData)
            {
                if (modifierData.m_Range.min == modifierData.m_Range.max)
                    return sliderData.m_Range.min;
                // Match forward extrapolation so the expanded vehicle limits
                // can be converted back to a policy without clipping them.
                return math.remap(modifierData.m_Range.min, modifierData.m_Range.max,
                    sliderData.m_Range.min, sliderData.m_Range.max, modifierDelta);
            }

            public static void AddModifierData(ref RouteModifier modifier, RouteModifierData modifierData, float delta)
            {
                switch (modifierData.m_Mode)
                {
                    case ModifierValueMode.Relative:
                        modifier.m_Delta.y = modifier.m_Delta.y * (1f + delta) + delta;
                        break;
                    case ModifierValueMode.Absolute:
                        modifier.m_Delta.x += delta;
                        break;
                    case ModifierValueMode.InverseRelative:
                        delta = 1f / math.max(0.001f, 1f + delta) - 1f;
                        modifier.m_Delta.y = modifier.m_Delta.y * (1f + delta) + delta;
                        break;
                }
            }

            public static float GetDeltaFromModifier(RouteModifier modifier, RouteModifierData modifierData)
            {
                return modifierData.m_Mode switch
                {
                    ModifierValueMode.Relative => modifier.m_Delta.y,
                    ModifierValueMode.Absolute => modifier.m_Delta.x,
                    ModifierValueMode.InverseRelative => (0f - modifier.m_Delta.y) / (1f + modifier.m_Delta.y),
                    _ => throw new ArgumentException(),
                };
            }

            private static void AddModifier(DynamicBuffer<RouteModifier> modifiers, RouteModifierData modifierData, float delta)
            {
                while (modifiers.Length <= (int)modifierData.m_Type)
                {
                    modifiers.Add(default);
                }
                RouteModifier modifier = modifiers[(int)modifierData.m_Type];
                AddModifierData(ref modifier, modifierData, delta);
                modifiers[(int)modifierData.m_Type] = modifier;
            }
        }

    }
}
