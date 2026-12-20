using NUnit.Framework;
using UnityEngine;
namespace Kocp.PlayerVisualHints.Tests
{
    public class VitalsRingGeometryTests
    {
        [TestCase(1,0)] [TestCase(.75f,90)] [TestCase(.5f,180)] [TestCase(.25f,270)] [TestCase(0,360)]
        public void ClockwiseLossMovesOnlyTheLeadingEdge(float fraction,float expected)
        { Assert.That(PlayerVitalsRingHint.StartAngle(fraction),Is.EqualTo(expected)); }
        [Test] public void GroundRingsCloseAtFullAndHideAtZeroWithoutChangingGameplay()
        {
            var go=new GameObject("Vitals test");
            try
            {
                var hint=go.AddComponent<PlayerVitalsRingHint>();
                hint.Present(new PlayerVisualState(Vector3.zero,true,new PlayerVitals(100,100,50,50,30)));
                var lines=go.GetComponentsInChildren<LineRenderer>(); Assert.That(lines.Length,Is.EqualTo(3));
                foreach(var line in lines){Assert.That(line.enabled,Is.True);Assert.That(line.loop,Is.True);}
                hint.Present(new PlayerVisualState(Vector3.one,true,new PlayerVitals(25,100)));
                Assert.That(lines[0].loop,Is.False);Assert.That(lines[1].enabled,Is.False);Assert.That(lines[2].enabled,Is.False);
                Assert.That(hint.FeetPosition,Is.EqualTo(Vector3.one));
                hint.Hide();foreach(var line in lines)Assert.That(line.enabled,Is.False);
            }
            finally{Object.DestroyImmediate(go);}
        }
    }
}
