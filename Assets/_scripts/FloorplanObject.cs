using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName ="Floorplan", menuName ="ScriptableObjects/FloorplanObject")]
public class FloorplanObject : ScriptableObject
{
    public List<Room> rooms = new();
    public float wallHeight;
    public Material defaultFloorMaterial;
    public Material defaultWallMaterial;
    public ModelList modelList;
    [System.Serializable]
    public class FloorArea
    {
        public float x, y, w, h;
    }
    [System.Serializable]
    public class Door
    {
        public string name;
        public float x;
        public float y;
        public float r;
        public float width;   
        public float height;
        public float offset;
        public GameObject prefab; 
    }
    [System.Serializable]
    public class Furniture
    {
        public string name;
        // x, y: footprint center in meters; w, h: footprint along local X/Z; z: height; r: yaw in degrees.
        public float x, y, w, h, z,r,offset;
    }
    [System.Serializable]
    public class Room
    {
        public Material floorMaterial;
        public Material wallMaterial;
        public string name;
        public List<FloorArea> floor = new();
        public List<Furniture> furniture = new();
        public List<Door> doors = new();
    }

    [System.Serializable]
    public class RoomFromJson
    {
        public float height;
        public float width;
        public List<Furniture> objects = new();
    }

}
