// Assets/Taniguchi/microphone_test.cs は未使用の Editor 名前空間を無条件に using している。
// 原本には触れず、Player ビルドにだけ空の名前空間を定義。Editor API は含めない。
// 元の using が削除されたら、このファイルは削除可能。
#if !UNITY_EDITOR
namespace UnityEditor.PackageManager.UI { internal static class M_PlayerBuildCompat { } }
#endif
