using UnityEditor;
// 방을 정리해 출구가 열린 뒤 출구로 걸어가는 중에 멈춤
var M = Ptc.GameMain.I;
await Wait.Until(() => M.state == "cleared" && (M.player.transform.position - M.level.gatePos).magnitude < 5f);
EditorApplication.isPaused = true;
return "paused gate";
