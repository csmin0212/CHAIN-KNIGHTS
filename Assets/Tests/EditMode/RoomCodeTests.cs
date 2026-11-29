using System.Collections.Generic;
using ChainKnights.Core.Net;
using NUnit.Framework;

namespace ChainKnights.Core.Tests
{
    /// <summary>방 코드: 광장 번호 ↔ 4글자가 서로 되돌아가는지, 이웃 번호가 비슷해 보이지 않는지.</summary>
    public class RoomCodeTests
    {
        [Test]
        public void RoundTrips()
        {
            var seen = new HashSet<string>();
            for (int id = 1; id <= 5000; id++)
            {
                string code = RoomCode.Encode(id);
                Assert.That(code, Has.Length.EqualTo(RoomCode.Length));
                Assert.That(code, Does.Not.Contain("I").And.Not.Contain("O"));
                Assert.IsTrue(seen.Add(code), code);
                Assert.IsTrue(RoomCode.TryDecode(code, out int back));
                Assert.AreEqual(id, back);
                Assert.IsTrue(RoomCode.TryDecode(" " + code.ToLowerInvariant() + " ", out back));
                Assert.AreEqual(id, back);
            }
        }

        [Test]
        public void RejectsBadCodes()
        {
            Assert.IsNull(RoomCode.Encode(0));
            Assert.IsFalse(RoomCode.TryDecode(null, out _));
            Assert.IsFalse(RoomCode.TryDecode("ABC", out _));
            Assert.IsFalse(RoomCode.TryDecode("ABCDE", out _));
            Assert.IsFalse(RoomCode.TryDecode("AB1D", out _));
            Assert.IsFalse(RoomCode.TryDecode("ABOD", out _));
            Assert.AreEqual('Q', RoomCode.Accept('q'));
            Assert.AreEqual('\0', RoomCode.Accept('o'));
            Assert.AreEqual('\0', RoomCode.Accept('3'));
        }

        [Test]
        public void NeighboursLookDifferent()
        {
            string a = RoomCode.Encode(1), b = RoomCode.Encode(2);
            int same = 0;
            for (int i = 0; i < RoomCode.Length; i++)
                if (a[i] == b[i])
                    same++;
            Assert.Less(same, 3, $"{a} / {b}");
        }
    }
}
