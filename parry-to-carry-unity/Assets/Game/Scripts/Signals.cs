namespace Ptc
{
    /// 적 공격 신호(섬광 · 레이저 · 바닥 표시)의 카툰풍 시안 스위치.
    /// 사용자가 확인하기 전에는 켜지 않음(2026-12-22: "신호 이펙트는 나한테 확인하고 적용해").
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class Signals
    {
        public static bool Cartoon = false;
    }
}
