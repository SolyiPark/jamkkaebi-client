using System;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// PlayMode 실행 전체를 시안 크기(1080×2400 세로)의 게임 화면에서 돌리고, 실행이 끝나면 원래 고른 크기로 되돌린 뒤
    /// 테스트가 더한 크기 항목을 지운다. 화면 크기를 보는 테스트 클래스에
    /// <c>[PrebuildSetup(typeof(TestScreenSize)), PostBuildCleanup(typeof(TestScreenSize))]</c>를 붙인다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>테스트 프레임워크가 플레이 모드에 들어가기 전에 <see cref="Setup"/>을, 나온 뒤에 <see cref="Cleanup"/>을 한 번씩 부른다.
    /// 붙인 클래스가 하나라도 실행에 들어 있으면 그 실행의 모든 테스트가 같은 크기에서 돈다. 테스트마다 크기를 바꾸지 않아
    /// 실행 도중 화면 크기와 렌더 텍스처가 바뀌지 않는다.</item>
    /// <item>고른 크기 항목이 이미 1080×2400이면 그대로 둔다. 아니면 같은 크기의 사용자 항목(예: 1080x2400 Portrait)을 고르고,
    /// 그런 항목이 없을 때만 <see cref="EntryName"/> 항목을 잠시 더한다.</item>
    /// <item>플레이 모드에 들어가며 도메인이 다시 읽히므로, 원래 고른 항목은 <c>SessionState</c>에 적어 둔다.</item>
    /// <item>예전 테스트와 임시 캡처 스크립트가 남긴 항목(<see cref="LegacyNames"/>)도 함께 지운다.</item>
    /// <item>항목을 고르고 지우는 공개 API가 없어 에디터 내부 형식(GameViewSizes, GameViewSizeGroup, GameView)을 리플렉션으로 쓴다.
    /// 찾지 못하면 로그만 남기고 넘어간다. 테스트 결과에는 영향이 없다.</item>
    /// </list>
    /// </remarks>
    internal sealed class TestScreenSize : IPrebuildSetup, IPostBuildCleanup
    {
        public const int Width = 1080;
        public const int Height = 2400;
        /// <summary>같은 크기의 항목이 없을 때 테스트가 잠시 더하는 크기 항목의 이름.</summary>
        public const string EntryName = "Jamkkaebi PlayMode test";
        /// <summary>예전 테스트와 임시 캡처 스크립트가 더하고 지우지 않은 크기 항목의 이름.</summary>
        public static readonly string[] LegacyNames =
        {
            "Gacha portrait", "Gacha previous", "DokkaebiDetail portrait", "DokkaebiDetail previous",
            "Building detail portrait", "Building detail previous", "Loading portrait", "Loading previous",
            "Reveal capture", "Previous"
        };

#if UNITY_EDITOR
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        // 실행 전에 고른 항목. "번호|너비|높이|이름"으로 적는다.
        private const string PreviousKey = "Jamkkaebi.TestScreenSize.Previous";
#endif

        /// <summary>테스트 프레임워크가 만든다.</summary>
        public TestScreenSize() { }

        /// <summary>플레이 모드에 들어가기 전: 지금 고른 항목을 적어 두고 게임 화면을 1080×2400으로 맞춘다. 실패하면 로그만 남긴다.</summary>
        public void Setup()
        {
#if UNITY_EDITOR
            try
            {
                object group = CurrentGroup();
                if (group == null) return;
                // 열린 Game 뷰가 없으면(배치 실행) 고른 항목이 없다. 그때는 크기만 맞춘다.
                int selected = SelectedIndex();
                object current = selected >= 0 && selected < (int)Call(group, "GetTotalCount") ? Call(group, "GetGameViewSize", selected) : null;
                // 지난 실행이 정리하지 못하고 끝났으면, 그때 적은 원래 항목을 지킨다.
                if (current != null && string.IsNullOrEmpty(UnityEditor.SessionState.GetString(PreviousKey, null)))
                    UnityEditor.SessionState.SetString(PreviousKey,
                        $"{selected}|{Get<int>(current, "width")}|{Get<int>(current, "height")}|{NameOf(current)}");
                if (current != null && IsTestSize(current)) return;
                int same = current != null ? IndexOf(group, size => IsTestSize(size) && !IsTestEntry(NameOf(size))) : -1;
                if (same >= 0) Select(same);
                else UnityEditor.PlayModeWindow.SetCustomRenderingResolution(Width, Height, EntryName);
            }
            catch (Exception error) { Debug.Log("게임 화면을 1080×2400으로 바꾸지 못했습니다: " + error.Message); }
#endif
        }

        /// <summary>실행이 끝난 뒤: 원래 고른 항목을 다시 고르고, 테스트가 더한 항목과 예전 테스트가 남긴 항목을 지운다.</summary>
        public void Cleanup()
        {
#if UNITY_EDITOR
            try
            {
                object group = CurrentGroup();
                if (group == null) return;
                // 지울 항목을 고른 채로 지우지 않도록, 남길 항목을 먼저 고른다. 지운 뒤에는 번호가 당겨질 수 있어 다시 고른다.
                // 열린 Game 뷰가 없으면 고르기는 아무 일도 하지 않고 항목만 지운다.
                int keep = KeptIndex(group, UnityEditor.SessionState.GetString(PreviousKey, null));
                object kept = Call(group, "GetGameViewSize", keep);
                Select(keep);
                RemoveTestEntries();
                if (Call(group, "IndexOf", kept) is int index && index >= 0) Select(index);
                Call(Sizes(), "SaveToHDD");
            }
            catch (Exception error) { Debug.Log("게임 화면 크기 항목을 정리하지 못했습니다: " + error.Message); }
            finally { UnityEditor.SessionState.EraseString(PreviousKey); }
#endif
        }

#if UNITY_EDITOR
        private static bool IsTestEntry(string name) => name == EntryName || LegacyNames.Contains(name);

        private static bool IsTestSize(object size) =>
            Get<object>(size, "sizeType").ToString() == "FixedResolution" && Get<int>(size, "width") == Width && Get<int>(size, "height") == Height;

        /// <summary>
        /// 정리한 뒤 고를 항목의 번호. 적어 둔 항목(같은 번호·이름·크기, 번호가 바뀌었으면 같은 이름·크기)이 남을 항목이면 그것,
        /// 아니면(예전 테스트가 만든 항목을 고르고 있었음) 같은 크기의 남을 항목이다. 그것도 없으면 맨 앞(Free Aspect)이다.
        /// </summary>
        private static int KeptIndex(object group, string previous)
        {
            string[] parts = previous?.Split(new[] { '|' }, 4);
            if (parts == null || parts.Length < 4 || !int.TryParse(parts[0], out int index)
                || !int.TryParse(parts[1], out int width) || !int.TryParse(parts[2], out int height))
                return 0;
            string name = parts[3];
            bool Same(object size) => NameOf(size) == name && Get<int>(size, "width") == width && Get<int>(size, "height") == height;
            if (!IsTestEntry(name))
            {
                if (index < (int)Call(group, "GetTotalCount") && Same(Call(group, "GetGameViewSize", index))) return index;
                int moved = IndexOf(group, Same);
                if (moved >= 0) return moved;
            }
            int similar = IndexOf(group, size => !IsTestEntry(NameOf(size)) && Get<int>(size, "width") == width && Get<int>(size, "height") == height);
            return similar >= 0 ? similar : 0;
        }

        /// <summary>모든 플랫폼 묶음에서 테스트가 만든 사용자 항목을 지운다.</summary>
        private static void RemoveTestEntries()
        {
            object sizes = Sizes();
            Type groupType = EditorType("GameViewSizeGroupType");
            foreach (object type in Enum.GetValues(groupType))
            {
                // 쓰지 않는 플랫폼 묶음이 없거나 막혀 있어도 나머지는 정리한다.
                try
                {
                    object group = Call(sizes, "GetGroup", type);
                    if (group == null) continue;
                    int builtin = (int)Call(group, "GetBuiltinCount");
                    for (int i = (int)Call(group, "GetTotalCount") - 1; i >= builtin; i--)
                        if (IsTestEntry(NameOf(Call(group, "GetGameViewSize", i))))
                            Call(group, "RemoveCustomSize", i);
                }
                catch (Exception error) { Debug.Log($"{type} 크기 항목을 정리하지 못했습니다: " + error.Message); }
            }
        }

        private static int IndexOf(object group, Func<object, bool> match)
        {
            int total = (int)Call(group, "GetTotalCount");
            for (int i = 0; i < total; i++)
                if (match(Call(group, "GetGameViewSize", i))) return i;
            return -1;
        }

        private static int SelectedIndex()
        {
            object view = GameViews().FirstOrDefault();
            return view != null ? Get<int>(view, "selectedSizeIndex") : -1;
        }

        /// <summary>Game 뷰에서 크기 메뉴를 고른 것처럼 항목을 고른다.</summary>
        private static void Select(int index)
        {
            foreach (object view in GameViews())
            {
                MethodInfo pick = view.GetType().GetMethod("SizeSelectionCallback", Any);
                if (pick != null) pick.Invoke(view, new object[] { index, null });
                else view.GetType().GetProperty("selectedSizeIndex", Any)?.SetValue(view, index);
            }
        }

        private static Object[] GameViews()
        {
            Type type = EditorType("GameView");
            return type != null ? Resources.FindObjectsOfTypeAll(type) : Array.Empty<Object>();
        }

        private static object Sizes()
        {
            Type type = EditorType("GameViewSizes");
            Type singleton = typeof(UnityEditor.ScriptableSingleton<>).MakeGenericType(type);
            return singleton.GetProperty("instance", Any)?.GetValue(null);
        }

        private static object CurrentGroup()
        {
            object sizes = Sizes();
            return sizes?.GetType().GetProperty("currentGroup", Any)?.GetValue(sizes);
        }

        private static Type EditorType(string name) => typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor." + name);

        private static string NameOf(object size) => size != null ? Get<string>(size, "baseText") : null;

        private static T Get<T>(object target, string property) =>
            (T)target.GetType().GetProperty(property, Any).GetValue(target);

        /// <summary>이름과 인자 수가 맞는 메서드를 부른다. 겹치는 이름이 있어도 고를 수 있게 인자 수로 가린다.</summary>
        private static object Call(object target, string method, params object[] args)
        {
            MethodInfo info = target.GetType().GetMethods(Any)
                .FirstOrDefault(m => m.Name == method && m.GetParameters().Length == args.Length);
            if (info == null) throw new MissingMethodException(target.GetType().Name, method);
            return info.Invoke(target, args);
        }
#endif
    }
}
