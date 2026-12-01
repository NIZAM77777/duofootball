using System.Linq;
using MFR.Core;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class SmokeTests
    {
        [Test]
        public void Core_HasNoUnityReference()
        {
            var refs = typeof(MatchConfig).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();
            Assert.That(refs.Where(n => n.StartsWith("UnityEngine") || n.StartsWith("UnityEditor")), Is.Empty,
                "MFR.Core must not reference Unity: " + string.Join(", ", refs));
        }
    }
}
