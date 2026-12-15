using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static FloorplanObject;

/// <summary>Placement rules in room space (meters), shared by the miniature and the full-scale view.</summary>
public static class RoomRules
{
    public const float CellSize = 0.05f;
    public const float WallHeight = 2.7f;
    public const float MinRoomSize = 1f;
    public const float MaxRoomSize = 10f;
    private const float DoorHeight = 2.1f;
    private const float DoorDepth = 0.1f;
    private const float Tolerance = 0.001f;

    public static bool IsDoor(Furniture item) => item.name == "door";

    public static bool IsValidSize(float width, float height) =>
        width >= MinRoomSize - Tolerance && width <= MaxRoomSize + Tolerance &&
        height >= MinRoomSize - Tolerance && height <= MaxRoomSize + Tolerance;

    public static Furniture FromArea(RoomFromJson room, string name, Rect area, Vector3 naturalSize)
    {
        Furniture item = new() { name = name, x = area.center.x, y = area.center.y };

        if (IsDoor(item))
        {
            bool onSide = area.xMin < Tolerance || area.xMax > room.width - Tolerance;
            bool onEnd = area.yMin < Tolerance || area.yMax > room.height - Tolerance;
            if (!onSide && !onEnd) return null;
            bool vertical = onSide && (!onEnd || area.height >= area.width);
            item.w = vertical ? area.height : area.width;
            item.h = DoorDepth;
            item.z = DoorHeight;
            SnapToWall(room, item, vertical);
            return item;
        }

        // Match the model's long side to the area's long side, then put its back to the nearest wall.
        bool aligned = naturalSize.x >= naturalSize.z == area.width >= area.height;
        item.w = aligned ? area.width : area.height;
        item.h = aligned ? area.height : area.width;
        if (aligned) item.r = area.yMin <= room.height - area.yMax ? 0 : 180;
        else item.r = area.xMin <= room.width - area.xMax ? 90 : 270;
        item.z = naturalSize.y * Mathf.Min(item.w / naturalSize.x, item.h / naturalSize.z);
        return item;
    }

    public static void SnapToWall(RoomFromJson room, Furniture door, bool? vertical = null)
    {
        float toSide = Mathf.Min(door.x, room.width - door.x);
        float toEnd = Mathf.Min(door.y, room.height - door.y);
        if (vertical ?? toSide < toEnd)
        {
            bool left = door.x < room.width / 2f;
            door.x = left ? 0 : room.width;
            door.r = left ? 90 : 270;
            door.y = Mathf.Clamp(door.y, door.w / 2f, Mathf.Max(door.w / 2f, room.height - door.w / 2f));
        }
        else
        {
            bool near = door.y < room.height / 2f;
            door.y = near ? 0 : room.height;
            door.r = near ? 0 : 180;
            door.x = Mathf.Clamp(door.x, door.w / 2f, Mathf.Max(door.w / 2f, room.width - door.w / 2f));
        }
    }

    /// <summary>True when the item fits; offset is the top of whatever it would rest on.</summary>
    public static bool Evaluate(RoomFromJson room, Furniture item, out float offset, ICollection<Furniture> ignore = null)
    {
        offset = 0;
        bool fits = IsInside(room, item);
        foreach (Furniture other in room.objects)
        {
            if (other == item || IsDoor(other) != IsDoor(item) || (ignore != null && ignore.Contains(other))) continue;
            if (!Overlaps(item, other)) continue;
            if (!IsDoor(item) && Contains(other, item)) offset = Mathf.Max(offset, other.offset + other.z);
            else fits = false;
        }
        return fits && offset + item.z <= WallHeight + Tolerance;
    }

    public static bool IsInside(RoomFromJson room, Furniture item)
    {
        if (IsDoor(item)) return item.w <= (item.r % 180 == 0 ? room.width : room.height) + Tolerance;
        return Corners(item).All(c => c.x >= -Tolerance && c.x <= room.width + Tolerance &&
                                      c.y >= -Tolerance && c.y <= room.height + Tolerance);
    }

    /// <summary>Items stacked on top of this one, which must move along with it.</summary>
    public static List<Furniture> Riders(RoomFromJson room, Furniture item) =>
        room.objects.Where(o => o != item && !IsDoor(o) && !IsDoor(item) &&
                                o.offset >= item.offset + item.z - Tolerance && Contains(item, o)).ToList();

    public static void Remove(RoomFromJson room, Furniture item)
    {
        room.objects.Remove(item);
        foreach (Furniture o in room.objects.Where(o => !IsDoor(o)).OrderBy(o => o.offset).ToList())
            o.offset = room.objects.Where(s => !IsDoor(s) && s.offset < o.offset && Contains(s, o))
                                   .Select(s => s.offset + s.z).DefaultIfEmpty(0).Max();
    }

    /// <summary>Resizes the room, carrying doors on the moved walls. Leaves the room untouched when something would not fit.</summary>
    public static bool TryResize(RoomFromJson room, float width, float height)
    {
        if (!IsValidSize(width, height)) return false;
        RoomFromJson target = new() { width = width, height = height };
        if (!room.objects.All(o => IsInside(target, o))) return false;

        List<Furniture> doors = room.objects.Where(IsDoor).ToList();
        var before = doors.Select(d => (d.x, d.y)).ToList();
        float oldWidth = room.width, oldHeight = room.height;
        foreach (Furniture door in doors)
        {
            bool vertical = door.r % 180 != 0;
            if (vertical && door.r == 270) door.x = width;
            if (!vertical && door.r == 180) door.y = height;
            SnapToWall(target, door, vertical);
        }
        room.width = width;
        room.height = height;
        if (doors.All(d => Evaluate(room, d, out _))) return true;

        for (int i = 0; i < doors.Count; i++) (doors[i].x, doors[i].y) = before[i];
        room.width = oldWidth;
        room.height = oldHeight;
        return false;
    }

    private static (Vector2 right, Vector2 forward) Axes(Furniture item)
    {
        float yaw = item.r * Mathf.Deg2Rad;
        return (new Vector2(Mathf.Cos(yaw), -Mathf.Sin(yaw)), new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw)));
    }

    private static Vector2[] Corners(Furniture item)
    {
        var (right, forward) = Axes(item);
        Vector2 center = new(item.x, item.y), a = right * item.w / 2f, b = forward * item.h / 2f;
        return new[] { center + a + b, center + a - b, center - a - b, center - a + b };
    }

    private static bool Contains(Furniture outer, Furniture inner)
    {
        var (right, forward) = Axes(outer);
        Vector2 center = new(outer.x, outer.y);
        return Corners(inner).All(c => Mathf.Abs(Vector2.Dot(c - center, right)) <= outer.w / 2f + Tolerance &&
                                       Mathf.Abs(Vector2.Dot(c - center, forward)) <= outer.h / 2f + Tolerance);
    }

    private static bool Overlaps(Furniture a, Furniture b)
    {
        Vector2[] ca = Corners(a), cb = Corners(b);
        var (ar, af) = Axes(a);
        var (br, bf) = Axes(b);
        foreach (Vector2 axis in new[] { ar, af, br, bf })
        {
            float gap = Mathf.Max(ca.Min(c => Vector2.Dot(c, axis)), cb.Min(c => Vector2.Dot(c, axis))) -
                        Mathf.Min(ca.Max(c => Vector2.Dot(c, axis)), cb.Max(c => Vector2.Dot(c, axis)));
            if (gap >= -Tolerance) return false;
        }
        return true;
    }
}
