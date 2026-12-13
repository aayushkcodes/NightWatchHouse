using System;
using System.Collections.Generic;
using NightWatch.Contracts;
using NUnit.Framework;
namespace NightWatch.Tests.EditMode.Contracts
{
    public sealed class ContractValueTests
    {
        [Test]
        public void IdentifiersUseOrdinalEqualityAndDefaultsAreInvalid()
        {
            Assert.That(new PlayerId("a"), Is.EqualTo(new PlayerId("a")));
            Assert.That(new PlayerId("a"), Is.Not.EqualTo(new PlayerId("A")));
            Assert.That(default(PlayerId).IsValid, Is.False);
            Assert.Throws<ArgumentException>(() => new LocationId(" "));
            Assert.That(InitialAnchors.CellarHatch.Value, Is.EqualTo("CellarHatch"));
        }
        [Test]
        public void CommandArgsAndSnapshotListsAreDefensivelyCopied()
        {
            var args = new Dictionary<string, string> { ["fixture"] = "original" };
            var command = new CommandEnvelope(1, Guid.NewGuid(), 0, 1, "Fixture.Action", InitialAnchors.Window, args);
            args["fixture"] = "changed";
            Assert.That(command.Args["fixture"], Is.EqualTo("original"));
            Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)command.Args).Add("other", "value"));
            var inventory = new List<ItemStack> { new ItemStack("Fixture.Item", 1) };
            var view = new PlayerView(new PlayerId("a"), inventory, 0, false, "Fixture.None");
            inventory.Clear();
            Assert.That(view.Inventory.Count, Is.EqualTo(1));
            Assert.Throws<NotSupportedException>(() => ((IList<ItemStack>)view.Inventory).Clear());
        }
        [Test]
        public void NonfiniteWorldCoordinatesAreRejected()
        {
            Assert.Throws<ArgumentException>(() => new WorldVector(float.NaN, 0, 0));
            Assert.Throws<ArgumentException>(() => new WorldVector(0, float.PositiveInfinity, 0));
        }
    }
}
