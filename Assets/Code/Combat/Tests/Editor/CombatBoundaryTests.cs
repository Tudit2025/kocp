using System.Linq;
using Kocp.Combat.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Kocp.Combat.Tests
{
    public sealed class CombatBoundaryTests
    {
        GameObject actor;
        DamageableTarget target;
        [SetUp] public void SetUp()
        {
            actor = new GameObject("Combat boundary test");
            target = actor.AddComponent<DamageableTarget>();
            target.ResetTarget();
        }
        [TearDown] public void TearDown() => Object.DestroyImmediate(actor);

        [Test] public void CombatAssemblyDoesNotDependOnWeaponsAnimationOrInput()
        {
            Assert.That(typeof(DamageableTarget).Assembly.GetReferencedAssemblies()
                .Any(a => a.Name.StartsWith("Kocp.") || a.Name == "Unity.InputSystem"), Is.False);
        }
        [Test] public void DamageAndResetNeverChangeActorTransformWithOrWithoutObservers()
        {
            foreach (bool observe in new[] { false, true })
            {
                target.ResetTarget();
                actor.transform.SetPositionAndRotation(new Vector3(2, 3, 4), Quaternion.Euler(0, 87, 0));
                var position = actor.transform.position; var rotation = actor.transform.rotation;
                int deaths = 0;
                System.Action<TargetHit> listener = hit => deaths++;
                if (observe) target.Incapacitated += listener;
                target.ApplyDamage(10000);
                Assert.That(deaths, Is.EqualTo(observe ? 1 : 0));
                Assert.That(target.Health, Is.Zero);
                Assert.That(Quaternion.Angle(rotation, actor.transform.rotation), Is.LessThan(.001f));
                target.ResetTarget();
                Assert.That(actor.transform.position, Is.EqualTo(position));
                Assert.That(Quaternion.Angle(rotation, actor.transform.rotation), Is.LessThan(.001f));
                target.Incapacitated -= listener;
            }
        }
        [Test] public void ExplicitFallPresentationRestoresOnlyItsOwnRotation()
        {
            var view = actor.AddComponent<TargetFallPresentation>(); view.Bind();
            actor.transform.rotation = Quaternion.Euler(0, 91, 0);
            var standing = actor.transform.rotation;
            target.ResetTarget();
            Assert.That(Quaternion.Angle(standing, actor.transform.rotation), Is.LessThan(.001f));
            int notifications = 0; target.Incapacitated += hit => notifications++;
            target.ApplyDamage(10000); target.ApplyDamage(10000);
            Assert.That(notifications, Is.EqualTo(1));
            Assert.That(Quaternion.Angle(standing, actor.transform.rotation), Is.EqualTo(65).Within(.01f));
            target.ResetTarget();
            Assert.That(Quaternion.Angle(standing, actor.transform.rotation), Is.LessThan(.001f));
            view.enabled = false;
            target.ApplyDamage(10000);
            Assert.That(Quaternion.Angle(standing, actor.transform.rotation), Is.LessThan(.001f));
        }
    }
}
