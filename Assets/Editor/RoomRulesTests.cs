using NUnit.Framework;
using UnityEngine;
using static FloorplanObject;

public class RoomRulesTests
{
    private static RoomFromJson Room(params Furniture[] items)
    {
        RoomFromJson room = new() { width = 5, height = 3 };
        room.objects.AddRange(items);
        return room;
    }

    private static Furniture Box(float x, float y, float w = 1, float h = 1, float z = 0.5f, float r = 0, float offset = 0) =>
        new() { name = "desk", x = x, y = y, w = w, h = h, z = z, r = r, offset = offset };

    [Test]
    public void SideBySideFitsButPartialOverlapDoesNot()
    {
        RoomFromJson room = Room(Box(1, 1));
        Assert.IsTrue(RoomRules.Evaluate(room, Box(2, 1), out _));
        Assert.IsFalse(RoomRules.Evaluate(room, Box(1.9f, 1), out _));
    }

    [Test]
    public void RotationCountsAgainstTheWalls()
    {
        Assert.IsTrue(RoomRules.Evaluate(Room(), Box(0.5f, 1.5f), out _));
        Assert.IsFalse(RoomRules.Evaluate(Room(), Box(0.5f, 1.5f, r: 45), out _));
    }

    [Test]
    public void SmallItemRestsOnTheOneBelowAndFallsWhenItIsRemoved()
    {
        Furniture table = Box(1, 1), lamp = Box(1, 1, 0.2f, 0.2f);
        RoomFromJson room = Room(table);
        Assert.IsTrue(RoomRules.Evaluate(room, lamp, out float offset));
        Assert.AreEqual(0.5f, offset, 1e-4f);

        lamp.offset = offset;
        room.objects.Add(lamp);
        CollectionAssert.AreEqual(new[] { lamp }, RoomRules.Riders(room, table));
        RoomRules.Remove(room, table);
        Assert.AreEqual(0f, lamp.offset);
    }

    [Test]
    public void StackAboveTheCeilingIsRejected()
    {
        Assert.IsFalse(RoomRules.Evaluate(Room(Box(1, 1, z: 2.5f)), Box(1, 1, 0.2f, 0.2f), out _));
    }

    [Test]
    public void DoorNeedsAWall()
    {
        Vector3 size = new(1, 2, 0.1f);
        Assert.IsNull(RoomRules.FromArea(Room(), "door", new Rect(1, 1, 0.9f, 0.1f), size));

        Furniture right = RoomRules.FromArea(Room(), "door", new Rect(4.95f, 1, 0.05f, 0.9f), size);
        Assert.AreEqual((5f, 270f, 0.9f), (right.x, right.r, right.w));
        Furniture near = RoomRules.FromArea(Room(), "door", new Rect(2, 0, 0.8f, 0.05f), size);
        Assert.AreEqual((0f, 0f, 0.8f), (near.y, near.r, near.w));
    }

    [Test]
    public void FurnitureTurnsItsBackToTheNearestWall()
    {
        Vector3 bed = new(1.5f, 1, 2);
        Assert.AreEqual(90f, RoomRules.FromArea(Room(), "bed", new Rect(0, 1, 2, 1.5f), bed).r);
        Assert.AreEqual(270f, RoomRules.FromArea(Room(), "bed", new Rect(3, 1, 2, 1.5f), bed).r);
        Assert.AreEqual(180f, RoomRules.FromArea(Room(), "bed", new Rect(1, 1, 1.5f, 2), bed).r);
    }

    [Test]
    public void ResizeCarriesDoorsAndRefusesToCutFurniture()
    {
        Furniture door = new() { name = "door", x = 5, y = 1.5f, w = 0.9f, h = 0.1f, z = 2.1f, r = 270 };
        RoomFromJson room = Room(Box(3, 1), door);
        Assert.IsTrue(RoomRules.TryResize(room, 4, 3));
        Assert.AreEqual(4f, door.x);
        Assert.IsFalse(RoomRules.TryResize(room, 3, 3));
        Assert.AreEqual((4f, 4f), (room.width, door.x));
    }
}
