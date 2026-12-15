using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static FloorplanObject;

public class Rescale3DObject : MonoBehaviour
{
    public GameObject go;

    public Vector3 GetBoundSize() => WorldBounds(gameObject).size;

    public static Bounds WorldBounds(GameObject target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(target.transform.position, Vector3.one);
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
        return bounds;
    }

    public void FitBoxSize(float targetSize) {
        if (go == null)
        {
            return;
        }
        transform.localScale = new Vector3(targetSize, targetSize, targetSize);
        Vector3 currentSize = GetBoundSize();
        float[] values = { currentSize.x, currentSize.y, currentSize.z };
        float lagestSide = Mathf.Max(values);
        float newSize = targetSize * targetSize / lagestSide;
        transform.localScale = new Vector3(newSize, newSize, newSize);
        

    }

    public void FitSize(Vector3 targetSize, float r) {

        transform.rotation = Quaternion.identity;
        Vector3 currentSize = GetBoundSize();
        transform.localScale = Vector3.Scale(transform.localScale, new Vector3(
            targetSize.x / currentSize.x,
            targetSize.y / currentSize.y,
            targetSize.z / currentSize.z
        ));
        transform.localRotation = Quaternion.Euler(0f, r, 0f);

    }
}
