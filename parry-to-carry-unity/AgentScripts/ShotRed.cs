using System.Linq;
using UnityEditor;
// 빨간 공격 섬광이 막 터진 순간에 멈춤
var M = Ptc.GameMain.I;
M.forceKind = "red";
await Wait.Until(() => M.enemies.Any(e => e != null && e.Telegraphing && e.kind == "red" && e.t >= e.WindDur - 0.36f));
EditorApplication.isPaused = true;
return "paused red";
