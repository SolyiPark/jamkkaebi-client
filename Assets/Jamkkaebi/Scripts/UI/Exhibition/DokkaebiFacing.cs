using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 도깨비가 바라보는 방향. 앞모습·뒷모습 가운데 무엇을 그릴지와 좌우를 뒤집을지다.
    /// </summary>
    /// <remarks>
    /// 리깅 그림의 기본 방향: 앞모습은 화면 왼쪽 아래(카메라 쪽)를, 뒷모습은 화면 오른쪽 위(안쪽)를 본다.
    /// 그래서 오른쪽 아래로 걸을 때는 앞모습을, 왼쪽 위로 걸을 때는 뒷모습을 뒤집는다.
    /// </remarks>
    public readonly struct DokkaebiFacing : IEquatable<DokkaebiFacing>
    {
        /// <summary>처음 놓였을 때의 방향. 뒤집지 않은 앞모습이다.</summary>
        public static readonly DokkaebiFacing Default = new DokkaebiFacing(false, false);

        /// <summary>뒷모습을 그리는지.</summary>
        public bool Back { get; }

        /// <summary>그림을 좌우로 뒤집는지.</summary>
        public bool Flip { get; }

        public DokkaebiFacing(bool back, bool flip) { Back = back; Flip = flip; }

        /// <summary>
        /// 플랫폼 로컬 좌표에서 이만큼 움직일 때의 방향을 정한다. 위(+Y)로 가면 멀어지므로 뒷모습이다.
        /// </summary>
        /// <param name="localDelta">플랫폼 로컬 공간의 이동량. 화면과 같은 방향이며 확대·시차와 무관하다.</param>
        /// <param name="current">지금 방향. 위아래 또는 좌우로 거의 움직이지 않으면 그 축은 지금 것을 따른다.</param>
        public static DokkaebiFacing FromStep(Vector2 localDelta, DokkaebiFacing current)
        {
            const float epsilon = 1e-5f;
            bool movesVertically = Mathf.Abs(localDelta.y) > epsilon;
            bool movesSideways = Mathf.Abs(localDelta.x) > epsilon;
            if (!movesVertically && !movesSideways) return current;

            bool back = movesVertically ? localDelta.y > 0 : current.Back;
            // 앞모습은 왼쪽을, 뒷모습은 오른쪽을 기본으로 본다. 반대쪽으로 갈 때 뒤집는다.
            bool flip = movesSideways ? (back ? localDelta.x < 0 : localDelta.x > 0) : current.Flip;
            return new DokkaebiFacing(back, flip);
        }

        /// <summary>
        /// 보던 좌우 쪽은 그대로 두고 앞모습으로 돌린다. 상세 화면에서 얼굴을 보일 때 쓴다.
        /// 뒷모습과 앞모습은 기본으로 보는 좌우가 반대라, 뒷모습에서 돌아설 때는 뒤집기를 바꾼다.
        /// </summary>
        public DokkaebiFacing TowardViewer() => Back ? new DokkaebiFacing(false, !Flip) : this;

        public bool Equals(DokkaebiFacing other) => Back == other.Back && Flip == other.Flip;
        public override bool Equals(object obj) => obj is DokkaebiFacing other && Equals(other);
        public override int GetHashCode() => (Back ? 2 : 0) | (Flip ? 1 : 0);
        public override string ToString() => (Back ? "Back" : "Front") + (Flip ? "+Flip" : "");
    }
}
