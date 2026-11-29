using System.Collections;
using ChainKnights.Client.UI;
using ChainKnights.Core.Cards;
using UnityEngine;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 공격 카드의 타격 연출: 무기 모양(베기 · 찌르기 · 강타 …)과 속성(불 · 얼음 · 바람 · 빛 · 어둠)을 파티클로 겹친다.
    /// 무기 궤적이 먼저 돌고, lead초 뒤에 맞는 순간(속성 터짐 · 숫자 · 밀려남)이 온다. 설계는 Docs/UI_목업_타격감.html.
    /// 이펙트는 Cartoon FX Remaster Free (HitFx). 프리팹이 없으면 예전 그림 터짐으로 돌아간다.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private const string TrailFire = "CFXR4 Sword Trail FIRE (360 Spiral)";
        private const string TrailIce = "CFXR4 Sword Trail ICE (360 Spiral)";
        private const string TrailPlain = "CFXR4 Sword Trail PLAIN (360 Spiral)";
        private const string ThinFire = "CFXR4 Sword Trail FIRE (360 Thin Spiral)";
        private const string ThinIce = "CFXR4 Sword Trail ICE (360 Thin Spiral)";
        private const string ThinPlain = "CFXR4 Sword Trail PLAIN (360 Thin Spiral)";
        private const string CrossFire = "CFXR4 Sword Hit FIRE (Cross)";
        private const string CrossIce = "CFXR4 Sword Hit ICE (Cross)";
        private const string CrossPlain = "CFXR4 Sword Hit PLAIN (Cross)";
        private const string HitFire = "CFXR3 Hit Fire B (Air)";
        private const string HitIce = "CFXR3 Hit Ice B (Air)";
        private const string HitLight = "CFXR3 Hit Light B (Air)";
        private const string HitRing = "CFXR3 Hit Misc A";
        private const string HitElectric = "CFXR3 Hit Electric C (Air)";
        private const string DarkBurst = "CFXR2 WW Enemy Explosion";
        private const string Souls = "CFXR2 Souls Escape";
        private const string Electrified = "CFXR Electrified 3";
        private const string Boom = "CFXR Explosion 1";
        private const string FireBoom = "CFXR3 Fire Explosion B";
        private const string Beam = "CFXR Impact Glowing HDR (Blue)";
        private const string GroundHit = "CFXR2 Ground Hit";
        private const string Puff = "CFXR3 Hit Misc F Smoke";
        private const string FlashFx = "CFXR Flash";
        private const string Star = "CFXR Hit D 3D (Yellow)";

        // 흰 검기(PLAIN)를 물들이는 색
        private static readonly Color WindTint = new Color(0.72f, 1f, 0.86f);
        private static readonly Color LightTint = new Color(1f, 0.9f, 0.55f);
        private static readonly Color DarkTint = new Color(0.72f, 0.5f, 1f);

        private bool HasHitFx => hitFx != null && hitFx.Has(TrailPlain);

        /// <summary>무기 궤적과 속성 터짐을 튼다. 맞는 순간까지 걸리는 시간(초)을 돌려준다.</summary>
        private float PlayAttackFx(HitStyle style, Element element, bool lightning, bool crit, RectTransform at)
        {
            // 적 그림 크기에 맞춘다 (보통 적 ≈ 170px 높이 → 1배, 큰 보스는 2배 남짓까지)
            float s = Mathf.Clamp(at.rect.height / 170f, 1f, 2.2f);
            float tilt = Random.Range(-25f, 25f);
            float lead;
            switch (style)
            {
                case HitStyle.Slash:
                    hitFx.Play(Trail(element), at, 1.5f * s, tilt, 1.3f, tint: TrailTint(element));
                    lead = 0.12f;
                    hitFx.Play(Cross(element), at, 1.0f * s, tilt, delay: lead, tint: TrailTint(element));
                    Sound.Play("sfx_slash", "sfx_hit");
                    break;
                case HitStyle.Great:
                    hitFx.Play(Trail(element), at, 2.3f * s, tilt, 1.15f, tint: TrailTint(element));
                    hitFx.Play(Thin(element), at, 1.2f * s, tilt + 40, 1.3f, 0.06f, tint: TrailTint(element));
                    lead = 0.2f;
                    hitFx.Play(Cross(element), at, 1.6f * s, tilt, delay: lead, tint: TrailTint(element));
                    hitFx.Play(Puff, at, 1.1f * s, delay: lead, offset: new Vector2(0, -40));
                    Sound.Play("sfx_slash_heavy", "sfx_hit");
                    break;
                case HitStyle.Twin:
                    hitFx.Play(Thin(element), at, 1.0f * s, 30, 1.7f, tint: TrailTint(element));
                    hitFx.Play(Thin(element), at, 1.0f * s, 210, 1.7f, 0.1f, tint: TrailTint(element));
                    lead = 0.08f;
                    hitFx.Play(Cross(element), at, 0.8f * s, 0, delay: lead, offset: new Vector2(-30, 20), tint: TrailTint(element));
                    hitFx.Play(Cross(element), at, 0.8f * s, 0, delay: lead + 0.1f, offset: new Vector2(30, -20), tint: TrailTint(element));
                    Sound.Play("sfx_slash", "sfx_hit", 0.8f);
                    StartCoroutine(SoundLater("sfx_slash", 0.1f, 0.8f));
                    break;
                case HitStyle.Dagger:
                    lead = 0.04f;
                    for (int i = 0; i < 3; i++)
                    {
                        var jitter = new Vector2(Random.Range(-60f, 60f), Random.Range(-50f, 50f));
                        hitFx.Play(Cross(element), at, 0.6f * s, Random.Range(0f, 90f), 1.3f, lead + i * 0.07f, jitter, tint: TrailTint(element));
                        StartCoroutine(SoundLater("sfx_slash", i * 0.07f, 0.55f));
                    }
                    break;
                case HitStyle.Claw:
                    lead = 0.1f;
                    for (int i = 0; i < 3; i++)
                        hitFx.Play(Cross(element), at, 0.75f * s, 60, 1.4f, lead + i * 0.07f, new Vector2(-50 + i * 50, 40 - i * 40), tint: TrailTint(element));
                    hitFx.Play(Thin(element), at, 0.9f * s, -60, 1.8f, tint: TrailTint(element));
                    Sound.Play("sfx_claw", "sfx_hit");
                    break;
                case HitStyle.Thrust:
                    // 얼음 · 바람 창은 빛나는 고리와 가로 빛줄기, 나머지는 길게 뻗는 별빛 (빛줄기는 물들이면 탁해진다)
                    if (element == Element.Ice || element == Element.Wind)
                        hitFx.Play(Beam, at, 0.7f * s, 0, 1.4f);
                    else
                        hitFx.Play(Star, at, 1.6f * s, 0, 1.3f);
                    lead = 0.1f;
                    Sound.Play("sfx_thrust", "sfx_hit");
                    break;
                case HitStyle.Smash:
                    hitFx.Play(Trail(element), at, 1.3f * s, 90, 1.6f, tint: TrailTint(element));
                    lead = 0.15f;
                    hitFx.Play(GroundHit, at, 1.8f * s, delay: lead, offset: new Vector2(0, -at.rect.height * 0.3f));
                    hitFx.Play(Puff, at, 1.2f * s, delay: lead, offset: new Vector2(0, -at.rect.height * 0.25f));
                    Sound.Play("sfx_smash", "sfx_hit");
                    break;
                case HitStyle.Core:
                    // 투사체(구슬)가 이미 날아와 닿았다: 바로 크게 터진다
                    lead = 0;
                    if (element == Element.Ice)
                    {
                        hitFx.Play(CrossIce, at, 1.6f * s);
                        hitFx.Play(HitIce, at, 1.2f * s, delay: 0.04f);
                        Sound.Play("sfx_ice", "sfx_magic");
                    }
                    else if (element == Element.Wind)
                    {
                        Whirl(at, s, 0.8f);
                        Sound.Play("sfx_wind", "sfx_magic");
                    }
                    else
                    {
                        hitFx.Play(Boom, at, 0.8f * s, smoke: false);
                        hitFx.Play(FireBoom, at, 1.2f * s, delay: 0.05f, smoke: false);
                        Sound.Play("sfx_fire", "sfx_magic");
                    }
                    break;
                case HitStyle.Magic:
                    lead = PlayMagicFx(element, lightning, at, s);
                    break;
                default:
                    lead = 0;
                    break;
            }
            bool light = style == HitStyle.Dagger || style == HitStyle.Twin || style == HitStyle.Claw;
            ElementHit(element, lightning && style == HitStyle.Magic, at, (light ? 0.7f : 1f) * s, lead);
            if (crit)
            {
                hitFx.Play(FlashFx, at, 0.7f * s, delay: lead);
                hitFx.Play(Star, at, 1.4f * s, delay: lead + 0.03f);
            }
            return lead;
        }

        private float PlayMagicFx(Element element, bool lightning, RectTransform at, float s)
        {
            if (lightning)
            {
                hitFx.Play(Electrified, at, 1.3f * s);
                hitFx.Play(Electrified, at, 0.8f * s, 0, 1.3f, 0.12f, new Vector2(40, 30));
                Sound.Play("sfx_thunder", "sfx_magic");
                return 0.1f;
            }
            switch (element)
            {
                case Element.Fire:
                    hitFx.Play(FireBoom, at, 1.5f * s, smoke: false);
                    hitFx.Play(Boom, at, 0.8f * s, delay: 0.12f, smoke: false);
                    Sound.Play("sfx_fire", "sfx_magic");
                    return 0.15f;
                case Element.Ice:
                    // 얼음 검기 두 겹이 엇갈려 돌며 눈보라처럼 감싼다
                    hitFx.Play(TrailIce, at, 1.8f * s, 0, 1.0f);
                    hitFx.Play(ThinIce, at, 1.3f * s, 140, 1.1f, 0.08f);
                    hitFx.Play(TrailIce, at, 1.2f * s, 250, 1.3f, 0.14f);
                    Sound.Play("sfx_ice", "sfx_magic");
                    return 0.25f;
                case Element.Wind:
                    Whirl(at, s, 1.2f);
                    Sound.Play("sfx_wind", "sfx_magic");
                    return 0.3f;
                case Element.Light:
                    hitFx.Play(Star, at, 1.6f * s);
                    hitFx.Play(FlashFx, at, 0.7f * s, delay: 0.08f);
                    Sound.Play("sfx_light", "sfx_magic");
                    return 0.12f;
                case Element.Dark:
                    hitFx.Play(Souls, at, 1.2f * s, delay: 0.12f);
                    hitFx.Play(ThinPlain, at, 1.4f * s, 0, 0.9f, tint: DarkTint);
                    Sound.Play("sfx_dark", "sfx_magic");
                    return 0.15f;
            }
            return 0;
        }

        /// <summary>
        /// 회오리: 바람색 검기 고리를 눕혀(타원) 아래에서 위로 점점 크게 쌓는다. 고리마다 시작 각과 시차가 달라 깔때기가 휘감아 오른다.
        /// </summary>
        private void Whirl(RectTransform at, float s, float size)
        {
            float h = Mathf.Max(at.rect.height, 150);
            for (int i = 0; i < 6; i++)
            {
                var y = -h * 0.45f + i * h * 0.2f;
                hitFx.Play(TrailPlain, at, (0.7f + i * 0.28f) * size * s, i % 2 == 0 ? 0 : 180, 1.1f, i * 0.045f, new Vector2(0, y), tilt: 68, tint: WindTint);
            }
            hitFx.Play(ThinPlain, at, 1.1f * size * s, 0, 1.2f, 0.18f, new Vector2(0, h * 0.35f), tilt: 68, tint: WindTint);
        }

        /// <summary>맞는 순간의 속성 터짐.</summary>
        private void ElementHit(Element element, bool lightning, RectTransform at, float s, float delay)
        {
            if (lightning)
            {
                hitFx.Play(HitElectric, at, 1.4f * s, delay: delay);
                return;
            }
            switch (element)
            {
                case Element.Fire: hitFx.Play(HitFire, at, 1.4f * s, delay: delay); break;
                case Element.Ice: hitFx.Play(HitIce, at, 1.2f * s, delay: delay); break;
                case Element.Wind: hitFx.Play(HitRing, at, 1.3f * s, delay: delay, tint: WindTint); break;
                case Element.Light: hitFx.Play(HitLight, at, 1.4f * s, delay: delay); break;
                case Element.Dark: hitFx.Play(DarkBurst, at, 0.9f * s, delay: delay); break;
            }
        }

        private static string Trail(Element e) => e == Element.Fire ? TrailFire : e == Element.Ice ? TrailIce : TrailPlain;
        private static string Thin(Element e) => e == Element.Fire ? ThinFire : e == Element.Ice ? ThinIce : ThinPlain;
        private static string Cross(Element e) => e == Element.Fire ? CrossFire : e == Element.Ice ? CrossIce : CrossPlain;

        private static Color? TrailTint(Element e)
        {
            switch (e)
            {
                case Element.Wind: return WindTint;
                case Element.Light: return LightTint;
                case Element.Dark: return DarkTint;
                default: return null;
            }
        }

        private static IEnumerator SoundLater(string name, float delay, float volume)
        {
            if (delay > 0)
                yield return new WaitForSeconds(delay);
            Sound.Play(name, "sfx_hit", volume);
        }
    }
}
