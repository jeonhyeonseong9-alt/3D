using System.Linq;
using UnityEditor;
// 노란 회전베기 기 모으기가 거의 찬 순간에 멈춤
var M = Ptc.GameMain.I;
M.forceKind = "yellow";
await Wait.Until(() => M.enemies.Any(e => e != null && e.Telegraphing && e.kind == "yellow" && e.t >= 1.45f));
EditorApplication.isPaused = true;
M.forceKind = "";
return "paused yellow";
