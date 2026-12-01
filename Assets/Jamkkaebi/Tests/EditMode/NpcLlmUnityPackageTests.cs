using System;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using NUnit.Framework;

namespace Jamkkaebi.Tests.EditMode
{
    /// <summary>
    /// LLMUnity 패키지가 대사 패키지의 연결부가 받아들이는 버전으로 설치돼 있는지 확인한다.
    /// 버전이 범위(3.0.3 이상 4.0.0 미만)를 벗어나면 연결부가 컴파일 오류 없이 통째로 빠지고 기기 안의 모델이 조용히 꺼진다.
    /// 그 상태를 패키지 버전을 올린 사람이 이 테스트의 실패로 알게 한다. 모델을 올리거나 대사를 만드는 것은 여기서 보지 않는다.
    /// </summary>
    public class NpcLlmUnityPackageTests
    {
        [Test]
        public void GameplayAssemblySeesTheLlmUnityPackage()
        {
            Assert.That(NpcDialogueModel.LlmUnityAvailable, Is.True,
                "ai.undream.llm이 3.0.3 이상 4.0.0 미만으로 설치돼 있어야 한다(Packages/manifest.json)");
        }

        [Test]
        public void PackageBridgeToLlmUnityIsCompiled()
        {
            // 연결부는 자동 참조가 꺼진 어셈블리에 있고, 그 어셈블리의 심볼이 켜졌을 때만 이 타입이 생긴다.
            Type bridge = Type.GetType("Jamkkaebi.Npc.LlmUnityRuntime, Jamkkaebi.Npc.Unity");

            Assert.That(bridge, Is.Not.Null, "대사 패키지의 LLMUnity 연결부가 빠졌다. LLMUnity 버전을 확인한다");
        }
    }
}
