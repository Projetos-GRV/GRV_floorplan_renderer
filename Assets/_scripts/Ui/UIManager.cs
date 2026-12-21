using System.Collections;
using System.IO;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using static FloorplanObject;

public class UIManager : MonoBehaviour
{
    private const float TrackingTimeout = 2f;

    [SerializeField]
    private GameObject _mainMenu;

    [SerializeField]
    private GameObject _usePreviousRoomBtn;

    [SerializeField]
    private GameObject _palette;

    [SerializeField]
    private TMP_Text _realScaleLabel;

    [SerializeField]
    private GridBoard _board;

    [SerializeField]
    private FloorplanBuilder _realRoom;

    [SerializeField]
    private XROrigin _origin;

    [SerializeField]
    private InputAction _toggleBoard = new(binding: "<XRController>{LeftHand}/{MenuButton}");

    private void OnEnable()
    {
        FloorplanManager.OnExecutionStart += OpenEditor;
        FloorplanManager.OnExecutionEnd += ShowMainMenu;
        _toggleBoard.performed += ToggleBoard;
        _toggleBoard.Enable();
    }

    private void OnDisable()
    {
        FloorplanManager.OnExecutionStart -= OpenEditor;
        FloorplanManager.OnExecutionEnd -= ShowMainMenu;
        _toggleBoard.performed -= ToggleBoard;
        _toggleBoard.Disable();
    }

    private IEnumerator Start()
    {
        _ = ModelLibrary.LoadAll();
        // The headset pose arrives a few frames after startup; until then the menu would open on the floor.
        float deadline = Time.time + TrackingTimeout;
        Transform head = _origin.Camera.transform;
        while (head.localPosition == Vector3.zero && Time.time < deadline) yield return null;
        ShowMainMenu();
    }

    private void ShowMainMenu()
    {
        if (_realRoom.gameObject.activeSelf) ToggleRealScale();
        _board.gameObject.SetActive(false);
        _palette.SetActive(false);
        _usePreviousRoomBtn.SetActive(File.Exists(FloorplanManager.SavePath));
        _mainMenu.SetActive(true);
        PlaceInFront(_mainMenu.transform, 1.5f, -0.1f, 0);
    }

    private void OpenEditor()
    {
        PlacedObject.Selected = null;
        _mainMenu.SetActive(false);
        _palette.SetActive(true);
        ShowBoard();
    }

    public void ToggleRealScale()
    {
        bool real = !_realRoom.gameObject.activeSelf;
        _realRoom.gameObject.SetActive(real);
        _realScaleLabel.text = real ? "Voltar ao projeto" : "Ver em escala real";

        RoomFromJson room = FloorplanManager.Room;
        Vector3 target = real ? new Vector3(room.width / 2f, FloorplanBuilder.FLOOR_TOP, room.height / 2f) : Vector3.zero;
        Transform rig = _origin.transform, head = _origin.Camera.transform;
        rig.position = new Vector3(target.x + rig.position.x - head.position.x, target.y, target.z + rig.position.z - head.position.z);
        Physics.SyncTransforms();

        if (real) _board.gameObject.SetActive(false);
        else ShowBoard();
    }

    private void ToggleBoard(InputAction.CallbackContext _)
    {
        if (!_realRoom.gameObject.activeSelf) return;
        if (_board.gameObject.activeSelf) _board.gameObject.SetActive(false);
        else ShowBoard();
    }

    private void ShowBoard()
    {
        _board.gameObject.SetActive(true);
        PlaceInFront(_board.transform, 0.65f, -0.5f, -25f);
    }

    private void PlaceInFront(Transform panel, float distance, float height, float tilt)
    {
        Transform head = _origin.Camera.transform;
        Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        if (forward == Vector3.zero) forward = Vector3.forward;
        panel.SetPositionAndRotation(head.position + forward * distance + Vector3.up * height,
            Quaternion.LookRotation(forward) * Quaternion.Euler(tilt, 0, 0));
    }
}
