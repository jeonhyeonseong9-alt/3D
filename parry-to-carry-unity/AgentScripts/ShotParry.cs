using UnityEditor;
// 패링이 막 성공한 순간(불꽃·고리가 터지는 중)에 멈춤
var M = Ptc.GameMain.I;
M.forceKind = "red";
int n0 = M.stats["parry"];
await Wait.Until(() => M.stats["parry"] > n0);
float t0 = UnityEngine.Time.realtimeSinceStartup;
await Wait.Until(() => UnityEngine.Time.realtimeSinceStartup - t0 > 0.09f);
EditorApplication.isPaused = true;
return "paused parry";
