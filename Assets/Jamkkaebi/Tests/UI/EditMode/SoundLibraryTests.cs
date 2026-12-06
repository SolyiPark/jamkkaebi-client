using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Jamkkaebi.Scripts.UI.Common.Audio;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 사운드 라이브러리가 코드의 이름마다 한 줄씩 맞추는지(넣어 둔 파일은 지키며), 이름으로 찾고 파일을 고르는지 확인한다.
    /// </summary>
    public sealed class SoundLibraryTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in _created)
                if (created) Object.DestroyImmediate(created);
            _created.Clear();
        }

        [Test]
        public void EnsureEntries_MakesOneRowPerNameInOrder()
        {
            SoundLibrary library = NewLibrary();

            Assert.That(library.EnsureEntries(), Is.True, "빈 라이브러리는 줄을 채운다");
            int effects = Enum.GetValues(typeof(SoundEffect)).Length - 1;   // None은 줄이 없다
            int music = Enum.GetValues(typeof(MusicTrack)).Length - 1;
            Assert.That(library.Effects.Count, Is.EqualTo(effects));
            Assert.That(library.Music.Count, Is.EqualTo(music));
            Assert.That(library.Find(SoundEffect.None), Is.Null);
            Assert.That(library.Find(SoundEffect.UiTap).Id, Is.EqualTo(SoundEffect.UiTap));
            Assert.That(library.Find(MusicTrack.MainTheme).Id, Is.EqualTo(MusicTrack.MainTheme));
            for (int i = 1; i < library.Effects.Count; i++)
                Assert.That((int)library.Effects[i].Id, Is.GreaterThan((int)library.Effects[i - 1].Id), "숫자 순으로 늘어놓는다");

            Assert.That(library.EnsureEntries(), Is.False, "맞춘 뒤에는 바꿀 것이 없다");
        }

        [Test]
        public void EnsureEntries_KeepsClipsDropsDuplicatesAndKeepsUnknownRows()
        {
            SoundLibrary library = NewLibrary();
            AudioClip tap = NewClip("tap");
            var effects = Field<List<SoundEffectEntry>>(library, "_effects");
            SoundEffectEntry kept = Entry(SoundEffect.UiTap, tap);
            effects.Add(Entry((SoundEffect)999, NewClip("old")));   // 코드에서 지운 이름
            effects.Add(Entry((SoundEffect)998));                    // 파일 없는 지운 이름
            effects.Add(kept);
            effects.Add(Entry(SoundEffect.UiTap));                   // 겹친 줄
            effects.Add(Entry(SoundEffect.None, NewClip("none")));  // "없음" 줄

            library.EnsureEntries();

            Assert.That(library.Find(SoundEffect.UiTap), Is.SameAs(kept), "넣어 둔 줄을 지킨다");
            Assert.That(library.Find(SoundEffect.UiTap).Clips, Is.EqualTo(new[] { tap }));
            Assert.That(library.Effects.Count(e => e.Id == SoundEffect.UiTap), Is.EqualTo(1), "겹친 줄은 앞의 것만 남긴다");
            Assert.That(library.Find(SoundEffect.None), Is.Null);
            Assert.That(library.Effects[library.Effects.Count - 1].Id, Is.EqualTo((SoundEffect)999),
                "없는 이름의 줄은 파일을 잃지 않게 맨 아래에 남긴다");
            Assert.That(library.Effects.Any(e => e.Id == (SoundEffect)998), Is.False, "파일 없는 지운 이름 줄은 지운다");
        }

        [Test]
        public void PickClip_SkipsEmptySlots()
        {
            AudioClip a = NewClip("a"), b = NewClip("b");
            Assert.That(Entry(SoundEffect.UiTap).HasClip, Is.False);
            Assert.That(Entry(SoundEffect.UiTap).PickClip(_ => 0), Is.Null);
            Assert.That(Entry(SoundEffect.UiTap, null, null).HasClip, Is.False);

            SoundEffectEntry entry = Entry(SoundEffect.UiTap, null, a, null, b);
            Assert.That(entry.HasClip, Is.True);
            Assert.That(entry.PickClip(_ => 0), Is.SameAs(a));
            Assert.That(entry.PickClip(_ => 1), Is.SameAs(b));
            Assert.That(entry.PickClip(count => count + 5), Is.SameAs(b), "범위 밖은 끝으로 맞춘다");
            int asked = 0;
            Assert.That(Entry(SoundEffect.UiTap, a).PickClip(count => asked = count), Is.SameAs(a));
            Assert.That(asked, Is.EqualTo(0), "하나뿐이면 고르지 않는다");
        }

        private SoundLibrary NewLibrary()
        {
            var library = ScriptableObject.CreateInstance<SoundLibrary>();
            _created.Add(library);
            return library;
        }

        private AudioClip NewClip(string name)
        {
            AudioClip clip = AudioClip.Create(name, 441, 1, 44100, false);
            _created.Add(clip);
            return clip;
        }

        private static SoundEffectEntry Entry(SoundEffect id, params AudioClip[] clips)
        {
            var entry = new SoundEffectEntry(id);
            if (clips != null && clips.Length > 0) SetField(entry, "_clips", clips);
            return entry;
        }

        private static T Field<T>(object target, string name) =>
            (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
