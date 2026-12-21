using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using System.Collections.Generic;
using System.Linq;
using static FloorplanObject;

public class FloorplanBuilder : MonoBehaviour
{
    // Espessura padrão de parede (profundidade no eixo perpendicular). Ajuste aqui ou exponha em FloorplanObject.
    private const float DEFAULT_WALL_THICKNESS = 0.1f;
    public const float FLOOR_TOP = DEFAULT_WALL_THICKNESS / 2;

    [SerializeField]
    private FloorplanObject _staticData;
    [SerializeField]
    private ModelList modelList;
    [SerializeField]
    private Material highlightMaterial;
    [SerializeField]
    private float wallHeight = RoomRules.WallHeight;
    // A miniatura não tem colisores em piso e parede, que bloqueariam o raio dos controles.
    [SerializeField]
    private bool miniature;

    private GameObject _currentRoom;

    public Transform Room => _currentRoom ? _currentRoom.transform : null;

    private void OnEnable()
    {
        FloorplanManager.OnRoomChanged += CreateRoom;
        if (FloorplanManager.Room != null) CreateRoom();
    }
    private void OnDisable()
    {
        FloorplanManager.OnRoomChanged -= CreateRoom;
        DestroyRoom();
    }
    public void CreateRoom()
    {
        DestroyRoom();
        RoomFromJson newdata = FloorplanManager.Room;

        Room room = new();
        room.name = "Novo Quarto";
        // As paredes são centradas na borda do piso, então a área cresce meia espessura para manter a medida interna.
        FloorArea floor = new();
        floor.x = -DEFAULT_WALL_THICKNESS / 2;
        floor.y = -DEFAULT_WALL_THICKNESS / 2;
        floor.w = newdata.width + DEFAULT_WALL_THICKNESS;
        floor.h = newdata.height + DEFAULT_WALL_THICKNESS;
        room.floor.Add(floor);
        room.furniture.AddRange(newdata.objects);

        foreach (var obj in newdata.objects.Where(RoomRules.IsDoor))
        {
            bool horizontal = obj.r % 180 == 0;
            Door door = new();
            door.name = obj.name;
            door.x = horizontal ? obj.x - obj.w / 2 : (obj.r == 90 ? floor.x : floor.x + floor.w);
            door.y = horizontal ? (obj.r == 0 ? floor.y : floor.y + floor.h) : obj.y - obj.w / 2;
            door.r = horizontal ? 0 : 90;
            door.width = obj.w;
            door.height = Mathf.Min(obj.z, wallHeight);
            door.offset = FLOOR_TOP;
            room.doors.Add(door);
        }

        FloorplanObject fromJson = ScriptableObject.CreateInstance<FloorplanObject>();
        fromJson.defaultWallMaterial = _staticData.defaultWallMaterial;
        fromJson.defaultFloorMaterial = _staticData.defaultFloorMaterial;
        fromJson.rooms.Add(room);
        fromJson.modelList = modelList;
        fromJson.wallHeight = wallHeight;
        BuildRooms(fromJson);
        Destroy(fromJson);
    }

    private void DestroyRoom() {
        if(_currentRoom)
        {
            _currentRoom.SetActive(false);
            Destroy(_currentRoom);
            _currentRoom = null;
        }
    }
    private void BuildRooms(FloorplanObject data)
    {
        foreach (var room in data.rooms)
        {
            if (room == null) continue;

            // Cria um GameObject contêiner para o cômodo
            GameObject comodoGO = new GameObject(string.IsNullOrEmpty(room.name) ? "Room" : room.name);
            comodoGO.transform.SetParent(transform, false);
            this._currentRoom = comodoGO;

            // 1) Gerar segmentos de parede a partir das áreas de piso, removendo sobreposições parciais
            List<WallSegment> walls = new List<WallSegment>();
            if (room.floor != null)
            {
                foreach (var floor in room.floor)
                {
                    if (floor == null) continue;
                    // Cria o chão (plano) como um cubo fino
                    GameObject floorGO = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    floorGO.transform.SetParent(comodoGO.transform, false);
                    floorGO.transform.localPosition = new Vector3(
                        floor.x + floor.w / 2f,
                        0f,
                        floor.y + floor.h / 2f
                    );
                    floorGO.transform.localScale = new Vector3(floor.w, 0.1f, floor.h);
                    floorGO.name = "Chao";
                    if (miniature) Destroy(floorGO.GetComponent<Collider>());
                    else floorGO.AddComponent<TeleportationArea>().interactionLayers = InteractionLayerMask.GetMask("Teleport");

                    // Aplica material de piso
                    var floorRenderer = floorGO.GetComponent<MeshRenderer>();
                    if (room.floorMaterial != null)
                        floorRenderer.material = room.floorMaterial;
                    else if (data.defaultFloorMaterial != null)
                        floorRenderer.material = data.defaultFloorMaterial;

                    // Definir segmentos de arestas no plano XZ
                    // Parede “topo”: horizontal em Z = floor.y, X de floor.x até floor.x + floor.w
                    var segTopo = new WallSegment(isHorizontal: true, coord: floor.y, start: floor.x, end: floor.x + floor.w);
                    // Parede “base”: horizontal em Z = floor.y + floor.h
                    var segBase = new WallSegment(isHorizontal: true, coord: floor.y + floor.h, start: floor.x, end: floor.x + floor.w);
                    // Parede “esquerda”: vertical em X = floor.x, Z de floor.y até floor.y + floor.h
                    var segEsq = new WallSegment(isHorizontal: false, coord: floor.x, start: floor.y, end: floor.y + floor.h);
                    // Parede “direita”: vertical em X = floor.x + floor.w
                    var segDir = new WallSegment(isHorizontal: false, coord: floor.x + floor.w, start: floor.y, end: floor.y + floor.h);

                    AddWallSegment(walls, segTopo);
                    AddWallSegment(walls, segBase);
                    AddWallSegment(walls, segEsq);
                    AddWallSegment(walls, segDir);
                }
            }

            // 2) Processar portas: subtrair intervalos de parede ocupados por portas e criar trechos de parede acima do vão
            if (room.doors != null && room.doors.Count > 0)
            {
                ProcessDoors(room, walls, comodoGO, data);
            }

            // 3) Instanciar os segmentos remanescentes de parede com altura completa
            float wallThickness = DEFAULT_WALL_THICKNESS;
            // Se quiser expor em FloorplanObject, troque para data.wallThickness (adicionar o campo).
            foreach (var seg in walls)
            {
                CreateWallGameObject(comodoGO, seg, room, data, yOffset: 0f, height: data.wallHeight, thickness: wallThickness);
            }

            // 4) Criar móveis, se houver
            if (room.furniture != null && room.furniture.Count > 0)
            {
                foreach (var furn in room.furniture)
                {
                    if (furn == null) continue;

                    var prefab = ModelLibrary.IsImported(furn.name)
                        ? ModelLibrary.Get(furn.name)
                        : data.modelList.Get(RoomRules.IsDoor(furn) ? "SingleDoor" : furn.name);
                    PlaceItem(furn, prefab, comodoGO.transform, data.wallHeight);
                }
            }
        }
    }

    /// <summary>
    /// Instancia o modelo com as medidas do item, com o centro da base na posição dele, pronto para ser pego pelos controles.
    /// </summary>
    private void PlaceItem(Furniture item, GameObject prefab, Transform parent, float maxDoorHeight)
    {
        bool isDoor = RoomRules.IsDoor(item);
        Vector3 size = new Vector3(item.w, isDoor ? Mathf.Min(item.z, maxDoorHeight) : item.z, item.h);

        GameObject root = CreateModel(prefab, size, item.name);
        root.layer = LayerMask.NameToLayer("Furniture");

        BoxCollider box = root.AddComponent<BoxCollider>();
        box.size = size;
        box.center = new Vector3(0, size.y / 2, 0);

        root.transform.SetParent(parent, false);
        root.transform.localPosition = new Vector3(item.x, item.offset + FLOOR_TOP, item.y);
        root.transform.localRotation = Quaternion.Euler(0, item.r, 0);

        root.AddComponent<XRSimpleInteractable>();
        root.AddComponent<PlacedObject>().Init(item, parent, highlightMaterial);
    }

    /// <summary>The model stretched to the size, under a root at the center of its base. No colliders.</summary>
    public static GameObject CreateModel(GameObject prefab, Vector3 size, string name)
    {
        GameObject model = prefab != null ? Instantiate(prefab) : GameObject.CreatePrimitive(PrimitiveType.Cube);
        if (model.TryGetComponent(out Rescale3DObject rescale)) rescale.FitSize(size, 0f);
        else model.transform.localScale = size;
        foreach (var modelCollider in model.GetComponentsInChildren<Collider>()) Destroy(modelCollider);

        GameObject root = new GameObject(name);
        Bounds bounds = Rescale3DObject.WorldBounds(model);
        model.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        model.transform.SetParent(root.transform, true);
        return root;
    }

    /// <summary>
    /// Processa portas em room.doors:
    /// - Subtrai intervalos de parede ocupados pela porta dos segmentos existentes em 'walls'.
    /// - Se door.height < data.wallHeight, instancia trecho de parede acima do vão.
    /// Essa versão reconstrói a lista de segmentos para evitar mutação durante iteração
    /// e usa tolerância para comparação de coordenadas.
    /// </summary>
    private void ProcessDoors(
        FloorplanObject.Room room,
        List<WallSegment> walls,
        GameObject comodoGO,
        FloorplanObject data)
    {
        if (room.doors == null || room.doors.Count == 0) return;

        float wallHeight = data.wallHeight;
        // Espessura de porta/parede; use constante ou campo em FloorplanObject se existir
        float defaultThickness = DEFAULT_WALL_THICKNESS;

        const float coordTolerance = 1e-4f; // ajuste se necessário

        // Iterar cada porta, atualizando a lista de segmentos a cada iteração
        foreach (var door in room.doors)
        {
            if (door == null) continue;

            bool horiz = door.r ==0;
            float coord, doorStart, doorEnd;
            if (horiz)
            {
                coord = door.y;
                doorStart = door.x;
                doorEnd = door.x + door.width;
            }
            else
            {
                coord = door.x;
                doorStart = door.y;
                doorEnd = door.y + door.width;
            }

            
            // Validação básica
            if (doorEnd <= doorStart)
            {
                Debug.LogWarning($"Porta '{door.name}': intervalo inválido doorStart={doorStart}, doorEnd={doorEnd}. Pulando.");
                continue;
            }
            if (door.height > wallHeight)
            {
                Debug.LogWarning($"Porta '{door.name}': height maior que wallHeight. Limitando.");
                door.height = wallHeight;
            }

            // Lista temporária para reconstruir segmentos após esta porta
            List<WallSegment> updatedWalls = new List<WallSegment>();

            // Opcional: log inicial
            // Debug.Log($"Processando porta '{door.name}', horiz={horiz}, coord={coord}, intervalo=[{doorStart}, {doorEnd}]");

            foreach (var seg in walls)
            {
                // Se não for colinear (orientação diferente ou coord fixa fora da tolerância), mantém
                if (seg.IsHorizontal != horiz || Mathf.Abs(seg.Coord - coord) > coordTolerance)
                {
                    updatedWalls.Add(seg);
                    continue;
                }

                // Agora sabemos que orientação bate e coord quase igual → verificar overlap
                float overlapStart = Mathf.Max(seg.Start, doorStart);
                float overlapEnd = Mathf.Min(seg.End, doorEnd);
                if (overlapEnd <= overlapStart)
                {
                    // Sem overlap: mantém inteiro
                    updatedWalls.Add(seg);
                }
                else
                {
                    // Há sobreposição → recortar seg em até duas partes
                    // Parte antes do vão: [seg.Start, doorStart)
                    if (seg.Start < doorStart)
                    {
                        updatedWalls.Add(new WallSegment(horiz, coord, seg.Start, doorStart));
                    }
                    // Parte depois do vão: (doorEnd, seg.End]
                    if (doorEnd < seg.End)
                    {
                        updatedWalls.Add(new WallSegment(horiz, coord, doorEnd, seg.End));
                    }

                    // Se porta não ocupa toda a altura, instanciar trecho superior de parede
                    if (door.height < wallHeight)
                    {
                        float upperHeight = wallHeight - door.offset - door.height ;
                        // Cria segmento igual ao vão no plano, mas só para a parte superior
                        var upperSeg = new WallSegment(horiz, coord, doorStart, doorEnd);
                        CreateWallGameObject(
                            comodoGO,
                            upperSeg,
                            room,
                            data,
                            yOffset: door.height + door.offset,
                            height: upperHeight,
                            thickness: defaultThickness
                        );
                    }
                    if(door.offset > 0)
                    {
                        
                        var lowerSegment = new WallSegment(horiz, coord, doorStart, doorEnd);
                        CreateWallGameObject(
                            comodoGO,
                            lowerSegment,
                            room,
                            data,
                            yOffset:0f,
                            height: door.offset,
                            thickness: defaultThickness
                        );
                    }
                }
            }

        
            walls.Clear();
            walls.AddRange(updatedWalls);
        }
    }


    /// <summary>
    /// Adiciona um segmento de parede, removendo sobreposições parciais com segmentos existentes.
    /// </summary>
    private void AddWallSegment(List<WallSegment> walls, WallSegment newSeg)
    {
        List<WallSegment> remaining = new List<WallSegment> { newSeg };
        var existingCopy = walls.ToList();
        foreach (var existing in existingCopy)
        {
            for (int i = remaining.Count - 1; i >= 0; i--)
            {
                var part = remaining[i];
                if (existing.IsColinear(part) && existing.HasOverlap(part))
                {
                    var (ovStart, ovEnd) = existing.GetOverlapInterval(part);
                    // Remover existing e re-adicionar fatias não sobrepostas
                    walls.Remove(existing);
                    if (existing.Start < ovStart)
                        walls.Add(new WallSegment(existing.IsHorizontal, existing.Coord, existing.Start, ovStart));
                    if (ovEnd < existing.End)
                        walls.Add(new WallSegment(existing.IsHorizontal, existing.Coord, ovEnd, existing.End));
                    // Ajustar parte do novo segmento
                    remaining.RemoveAt(i);
                    if (part.Start < ovStart)
                        remaining.Add(new WallSegment(part.IsHorizontal, part.Coord, part.Start, ovStart));
                    if (ovEnd < part.End)
                        remaining.Add(new WallSegment(part.IsHorizontal, part.Coord, ovEnd, part.End));
                }
            }
        }
        // Adicionar restantes
        foreach (var part in remaining)
            walls.Add(part);
    }

    /// <summary>
    /// Cria um cubo de parede para o segmento, com altura e yOffset opcionais, e espessura dada.
    /// </summary>
    private void CreateWallGameObject(
        GameObject parent,
        WallSegment seg,
        FloorplanObject.Room room,
        FloorplanObject data,
        float yOffset,
        float height,
        float thickness)
    {
        float length = seg.End - seg.Start;
        Vector3 pos;
        Vector3 scale;
        if (seg.IsHorizontal)
        {
            float xCenter = seg.Start + length / 2f;
            float zCoord = seg.Coord;
            pos = new Vector3(xCenter, yOffset + height / 2f, zCoord);
            scale = new Vector3(length, height, thickness);
        }
        else
        {
            float xCoord = seg.Coord;
            float zCenter = seg.Start + length / 2f;
            pos = new Vector3(xCoord, yOffset + height / 2f, zCenter);
            scale = new Vector3(thickness, height, length);
        }

        GameObject wallGO = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wallGO.transform.SetParent(parent.transform, false);
        if (miniature) Destroy(wallGO.GetComponent<Collider>());
        wallGO.transform.localPosition = pos;
        wallGO.transform.localScale = scale;
        wallGO.name = "Parede";

        var renderer = wallGO.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            if (room.wallMaterial != null)
                renderer.material = room.wallMaterial;
            else if (data.defaultWallMaterial != null)
                renderer.material = data.defaultWallMaterial;
        }
    }

    /// <summary>
    /// Representa um segmento de parede no plano XZ: orientação, coord fixa e intervalo Start-End.
    /// </summary>
    public class WallSegment
    {
        public bool IsHorizontal;
        public float Coord;  // se horizontal: Z fixa; se vertical: X fixa
        public float Start;  // menor valor em X (se horizontal) ou Z (se vertical)
        public float End;    // maior valor

        public WallSegment(bool isHorizontal, float coord, float start, float end)
        {
            IsHorizontal = isHorizontal;
            Coord = coord;
            Start = Mathf.Min(start, end);
            End = Mathf.Max(start, end);
        }

        public bool IsColinear(WallSegment other)
        {
            return this.IsHorizontal == other.IsHorizontal
                   && Mathf.Approximately(this.Coord, other.Coord);
        }

        public bool HasOverlap(WallSegment other)
        {
            if (!IsColinear(other)) return false;
            float overlapStart = Mathf.Max(this.Start, other.Start);
            float overlapEnd = Mathf.Min(this.End, other.End);
            return overlapEnd > overlapStart;
        }

        public (float overlapStart, float overlapEnd) GetOverlapInterval(WallSegment other)
        {
            float overlapStart = Mathf.Max(this.Start, other.Start);
            float overlapEnd = Mathf.Min(this.End, other.End);
            return (overlapStart, overlapEnd);
        }
    }
}

