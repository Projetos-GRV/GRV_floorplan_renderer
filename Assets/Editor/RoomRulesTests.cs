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
    public void MoveToPutsTheFootprintEdgesOnTheGrid()
    {
        Furniture desk = Box(0, 0, 1, 0.5f);
        RoomRules.MoveTo(Room(), desk, new Vector2(1.23f, 0.87f));
        Assert.AreEqual(1.2f, desk.x, 1e-4f);
        Assert.AreEqual(0.85f, desk.y, 1e-4f);

        desk.r = 90;
        RoomRules.MoveTo(Room(), desk, new Vector2(1.23f, 0.87f));
        Assert.AreEqual(1.25f, desk.x, 1e-4f);
        Assert.AreEqual(0.9f, desk.y, 1e-4f);
    }

    [Test]
    public void DoorGoesToTheNearestWallOnTheGrid()
    {
        Furniture door = RoomRules.Create("door", new Vector3(0.8f, 2.1f, 0.5f));
        Assert.AreEqual(RoomRules.DoorDepth, door.h);
        RoomRules.MoveTo(Room(), door, new Vector2(4.8f, 1.23f));
        Assert.AreEqual((5f, 270f), (door.x, door.r));
        Assert.AreEqual(1.2f, door.y, 1e-4f);
    }

    [Test]
    public void ChangeThatHitsANeighbourIsUndone()
    {
        Furniture desk = Box(1, 1);
        RoomFromJson room = Room(desk, Box(2.1f, 1));
        Assert.IsFalse(RoomRules.TryChange(room, desk, () => desk.w = 1.4f));
        Assert.AreEqual(1f, desk.w);
        Assert.IsTrue(RoomRules.TryChange(room, desk, () => desk.w = 1.2f));
    }

    [Test]
    public void ChangeRestacksAndRefusesToSwallowAFloorItem()
    {
        Furniture table = Box(1, 1), lamp = Box(1, 1, 0.2f, 0.2f, offset: 0.5f), box = Box(1.8f, 1, 0.2f, 0.2f);
        RoomFromJson room = Room(table, lamp, box);
        Assert.IsTrue(RoomRules.TryChange(room, table, () => table.z = 0.7f));
        Assert.AreEqual(0.7f, lamp.offset, 1e-4f);
        Assert.IsFalse(RoomRules.TryChange(room, table, () => table.w = 2f));
    }

    [Test]
    public void RotationCarriesWhatIsOnTop()
    {
        Furniture table = Box(1, 1, 1, 0.6f), lamp = Box(1.3f, 1, 0.2f, 0.2f, offset: 0.5f);
        RoomFromJson room = Room(table, lamp);
        Assert.IsTrue(RoomRules.TryRotate(room, table, 90));
        Assert.AreEqual((90f, 90f), (table.r, lamp.r));
        Assert.AreEqual(1f, lamp.x, 1e-4f);
        Assert.AreEqual(0.7f, lamp.y, 1e-4f);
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
