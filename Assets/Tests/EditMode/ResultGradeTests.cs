using ChainKnights.Core.Battle;
using NUnit.Framework;

namespace ChainKnights.Core.Tests
{
    public class ResultGradeTests
    {
        [Test]
        public void DefeatHasNoGrade()
        {
            Assert.AreEqual(-1, ResultGrade.Grade(false, 2, true, 5));
        }

        [Test]
        public void GradeCountsMissions()
        {
            Assert.AreEqual(0, ResultGrade.Grade(true, 9, false, 1));
            Assert.AreEqual(1, ResultGrade.Grade(true, 9, true, 1));
            Assert.AreEqual(2, ResultGrade.Grade(true, 6, true, 2));
            Assert.AreEqual(3, ResultGrade.Grade(true, 5, true, 3));
        }

        [Test]
        public void SwiftClearWithAllMissionsIsSPlus()
        {
            Assert.AreEqual(4, ResultGrade.Grade(true, 3, true, 3));
            Assert.AreEqual("S+", ResultGrade.Letters[ResultGrade.Grade(true, 2, true, 4)]);
            Assert.AreEqual(2, ResultGrade.Grade(true, 2, false, 4));
        }
    }
}
