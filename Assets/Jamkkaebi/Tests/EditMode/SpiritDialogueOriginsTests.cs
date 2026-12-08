using System;
using Jamkkaebi.Npc;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using NUnit.Framework;

namespace Jamkkaebi.Tests.EditMode
{
    /// <summary>
    /// 대사 생성기의 응답 값에서 대사가 나온 길(미리 만든 대사, 기다려 꺼낸 것, 그 자리에서 생성, 기본 대사, 정해진 대사)을
    /// 바르게 가리는지 확인한다. 생성기가 실제로 그 설명 글을 붙이는지는 패키지의 검증이 본다.
    /// </summary>
    public sealed class SpiritDialogueOriginsTests
    {
        [Test]
        public void Of_ClassifiesByNoteAndFallback()
        {
            Assert.That(SpiritDialogueOrigins.Of(false, false, NpcRequestManager.PrefetchedNote), Is.EqualTo(SpiritDialogueOrigin.None),
                "띄우지 않는 응답은 설명 글과 무관하게 대사 없음이다");
            Assert.That(SpiritDialogueOrigins.Of(true, false, NpcRequestManager.PrefetchedNote),
                Is.EqualTo(SpiritDialogueOrigin.Prefetched));
            Assert.That(SpiritDialogueOrigins.Of(true, false, NpcRequestManager.PrefetchWaitedNote),
                Is.EqualTo(SpiritDialogueOrigin.PrefetchedAfterWait), "기다려 꺼낸 것의 글에는 \"미리 만든 대사\"도 들어 있다");
            Assert.That(SpiritDialogueOrigins.Of(true, true, NpcRequestManager.FixedLinesNote), Is.EqualTo(SpiritDialogueOrigin.Fixed));
            Assert.That(SpiritDialogueOrigins.Of(true, true, "모델이 아직 준비되지 않음 → 기본 대사"),
                Is.EqualTo(SpiritDialogueOrigin.Default));
            Assert.That(SpiritDialogueOrigins.Of(true, false, null), Is.EqualTo(SpiritDialogueOrigin.Generated));
            Assert.That(SpiritDialogueOrigins.Of(null), Is.EqualTo(SpiritDialogueOrigin.None));
        }

        [Test]
        public void Label_NamesEveryOrigin()
        {
            foreach (SpiritDialogueOrigin origin in Enum.GetValues(typeof(SpiritDialogueOrigin)))
                Assert.That(SpiritDialogueOrigins.Label(origin), Is.Not.Empty, origin.ToString());

            Assert.That(SpiritDialogueOrigins.Label(SpiritDialogueOrigin.Prefetched), Is.EqualTo("미리 만든 대사"));
            Assert.That(SpiritDialogueOrigins.Label(SpiritDialogueOrigin.Generated), Is.EqualTo("그 자리에서 생성"));
            Assert.That(SpiritDialogueOrigins.Label(SpiritDialogueOrigin.Default), Is.EqualTo("기본 대사"));
            Assert.Throws<ArgumentException>(() => SpiritDialogueOrigins.Label((SpiritDialogueOrigin)99));
        }
    }
}
