namespace ChainKnights.Core.Net
{
    /// <summary>
    /// 방 코드: 방을 연 사람의 광장 번호(userid)를 4글자로 (예: UDVF). 서버는 모른다: 양쪽이 같은 규칙으로 바꾸고 되돌린다.
    /// 헷갈리는 I · O는 쓰지 않는다 (24글자). 번호를 곱해 섞어서 1, 2, 3번 방이 AAAB, AAAC처럼 보이지 않게.
    /// </summary>
    public static class RoomCode
    {
        public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        public const int Length = 4;

        private const int Space = 24 * 24 * 24 * 24;
        // 24와 서로소인 곱수 (2 · 3의 배수가 아님) → 0..Space-1에서 일대일
        private const long Mul = 7919, Add = 104729 % Space;
        private static readonly long Inverse = ModInverse(Mul, Space);

        /// <summary>광장 번호 → 4글자. 번호가 0 이하면 null (아직 광장 번호를 받지 못함).</summary>
        public static string Encode(int id)
        {
            if (id <= 0)
                return null;
            long n = ((id % Space) * Mul + Add) % Space;
            var chars = new char[Length];
            for (int i = Length - 1; i >= 0; i--)
            {
                chars[i] = Alphabet[(int)(n % 24)];
                n /= 24;
            }
            return new string(chars);
        }

        /// <summary>4글자 → 광장 번호. 대소문자 · 앞뒤 빈칸은 봐준다. 형식이 틀리면 false.</summary>
        public static bool TryDecode(string code, out int id)
        {
            id = 0;
            if (code == null)
                return false;
            code = code.Trim().ToUpperInvariant();
            if (code.Length != Length)
                return false;
            long n = 0;
            foreach (char c in code)
            {
                int digit = Alphabet.IndexOf(c);
                if (digit < 0)
                    return false;
                n = n * 24 + digit;
            }
            long raw = ((n - Add) % Space + Space) % Space * Inverse % Space;
            id = (int)raw;
            return id > 0;
        }

        /// <summary>코드 칸에 칠 수 있는 글자인지 (소문자는 대문자로 바꿔서 본다).</summary>
        public static char Accept(char c)
        {
            c = char.ToUpperInvariant(c);
            return Alphabet.IndexOf(c) >= 0 ? c : '\0';
        }

        private static long ModInverse(long a, long m)
        {
            long t = 0, newT = 1, r = m, newR = a % m;
            while (newR != 0)
            {
                long q = r / newR;
                (t, newT) = (newT, t - q * newT);
                (r, newR) = (newR, r - q * newR);
            }
            return (t % m + m) % m;
        }
    }
}
