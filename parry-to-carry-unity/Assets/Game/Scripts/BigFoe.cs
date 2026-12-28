using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 위쪽 보스 막대를 쓰는 큰 적의 공통점(녹타 · 세트 · 라메스). 게임 · 화면 · 봇은 이 타입으로만 봄.
    public abstract class BigFoe : Enemy
    {
        public bool phase2;
        public float camYawTarget;   // 난타 중 카메라가 돌아볼 방향
        public int heavyParried;
        public readonly List<string> patternLog = new List<string>();

        public abstract string Title { get; }
        public abstract Color TitleCol { get; }
        public virtual Color BarCol => G.C("b06cff");
        public virtual Color BarCol2 => BarCol;      // 2페이즈
        public virtual float BarTick => 0.6f;        // 막대의 눈금(2페이즈로 넘어가는 체력 비율)
        public virtual bool InBarrage => false;      // 패링만 할 수 있는 난타 중
        public virtual float AirK => 0f;
        public virtual bool AboutToAct => false;     // 곧 공격을 고름(봇이 미리 기를 모으는 때)
        public virtual bool OutOfReach => false;     // 지금은 때릴 수 없는 자리에 있음(거신)
        public virtual bool Scene => false;          // 연출 구간(태엽 정지를 못 씀)
        // 메아리 공명파가 새긴 울림(EchoResonance.cs)
        public int echoMark;
        public virtual Vector3 MarkPos => AimPoint;      // 고리가 뜨는 자리
        public virtual float MarkSize => 1.9f;
        public virtual bool EasyMark => false;           // 평타로도 터짐
        public virtual void Echoed(float k) { }          // 울림이 새겨지거나 터질 때 몸이 움찔
        /// 보스: 번쩍이고 조금만 밀림(강화 평타처럼 공격은 안 끊김)
        public override void RuneHurt(int dmg, Vector3 push, bool strong)
        {
            int h = hp;
            Quiet = true;
            try { TakeDamage(dmg, Vector3.forward, false); } finally { Quiet = false; }
            if (dead || hp >= h) return;
            Flash();
            if (ArmorNow == "") knock = push * 0.3f;
        }
        public virtual void FinisherHit(float g) { }
        public virtual void FinalBlow() { }
        public virtual void GetUp() { }
        /// 다른 물건(단검비 · 광선 등)이 이 적의 색으로 섬광을 낼 때
        public void Cue(Vector3 pos, string k) => FlashCue(pos, k);
        public override float RedR => 5.5f;
        public override float YellowR => 4.2f;
    }
}
