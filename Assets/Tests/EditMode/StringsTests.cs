using System.Collections.Generic;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;
using NUnit.Framework;

namespace ChainKnights.Tests
{
    public class StringsTests
    {
        [TearDown]
        public void Reset() => L.Use("ko", null);

        [Test]
        public void Korean_IsTheDefault_AndMissingKeysFallBackToTheKey()
        {
            Assert.AreEqual("전사", CardText.JobName(Job.Warrior));
            Assert.AreEqual("no.such.key", L.T("no.such.key"));
        }

        [Test]
        public void Effects_RenderThroughTheTable()
        {
            var effect = new SkillEffect(EffectKind.Damage, EffectTarget.EnemySingle, StatType.Physical, 100, 200);
            Assert.AreEqual("적 단일 물리 150", CardText.Describe(effect, 150));
            var buff = new SkillEffect(EffectKind.DamageUp, EffectTarget.AllAllies, StatType.Magic, 10, 20, turns: 3);
            Assert.AreEqual("아군 전원 3턴 마법 피해 +20", CardText.Describe(buff, 20));
            var draw = new SkillEffect(EffectKind.Draw, EffectTarget.Self, baseValue: 1, maxValue: 1);
            Assert.AreEqual("드로우 +1", CardText.Describe(draw, 1));
        }

        [Test]
        public void AnotherLanguage_OverridesOnlyWhatItDefines()
        {
            L.Use("en", new Dictionary<string, string> { ["job.warrior"] = "Warrior" });
            Assert.AreEqual("Warrior", CardText.JobName(Job.Warrior));
            Assert.AreEqual("수호자", CardText.JobName(Job.Guardian), "undefined keys fall back to Korean");
            Assert.AreEqual("en", L.Language);
        }
    }
}
