using UnityEditor;
// 고블린이 플레이어를 알아챈 직후("!" 표시)에 멈춤
var M = Ptc.GameMain.I;
await Wait.Until(() => { foreach (var e in M.enemies) if (e && e.alerted) return true; return false; });
float t0 = UnityEngine.Time.realtimeSinceStartup;
await Wait.Until(() => UnityEngine.Time.realtimeSinceStartup - t0 > 0.25f);
EditorApplication.isPaused = true;
return "paused alert";
