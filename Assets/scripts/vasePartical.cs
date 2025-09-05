using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public class vasePartical : MonoBehaviour
{
    [Header("vase data")]
    public List<vasePartical> vasePartNeighbors = new List<vasePartical>();
    public List<GameObject> vasePartNeighborsRequiredPosition = new List<GameObject>();
    public Transform vaseParticalPoint;
    public List<GameObject> vaseEdgePoints = new List<GameObject>();
    //public Dictionary<Transform, Transform> vaseEdgeToNeighborPart = new Dictionary<Transform, Transform>();
    //public Dictionary<Transform, Transform> edgeToEdge = new Dictionary<Transform, Transform>();
  
    [Header("overLapSphere settings")]
    public float overLapSphereRadius = 0.1f;
    public float detectionRadius = 0.1f;
    public LayerMask layerMask;

    [Header("gizmos settings")]
    public float gizmosSphereRadius = 0.02f;

    private void OnDrawGizmosSelected()
    {
        if (vaseEdgePoints.Count > 0 && vaseEdgePoints[0] != null)
        {
            Gizmos.color = Color.red;
            foreach (GameObject edgePoint in vaseEdgePoints)
            {
                Gizmos.DrawSphere(edgePoint.transform.position, overLapSphereRadius);
            }

            Gizmos.color = Color.blue;
            foreach (GameObject edgePoint in vaseEdgePoints)
            {
                Gizmos.DrawWireSphere(edgePoint.transform.position, detectionRadius);
            }
        }

        if (vasePartNeighbors.Count > 0)
        {
            Gizmos.color = Color.yellow;
            foreach (var neighbor in vasePartNeighbors)
            {
                if (neighbor != null)
                {
                    Gizmos.DrawSphere(neighbor.transform.position, gizmosSphereRadius);
                }
            }
        }

        if (vaseParticalPoint != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawSphere(vaseParticalPoint.position, gizmosSphereRadius);
        }

        if (vasePartNeighbors.Count > 0)
        {
            Gizmos.color = Color.black;

            foreach (var neighbor in vasePartNeighbors)
            {
                if (neighbor != null && vaseParticalPoint != null)
                {
                    Gizmos.DrawLine(vaseParticalPoint.position, neighbor.transform.position);
                }
            }
        }

        //if (vaseEdgeToNeighborPart.Count > 0)
        //{
        //    Gizmos.color = Color.black;
        //    foreach (var kvp in vaseEdgeToNeighborPart)
        //    {
        //        if (kvp.Key != null && kvp.Value != null)
        //        {
        //            Gizmos.DrawLine(kvp.Key.position, kvp.Value.position);
        //            Debug.Log("Distance from " + kvp.Key.name + " to " + kvp.Value.name + " : " + Vector3.Distance(kvp.Key.position, kvp.Value.position));
        //        }
        //    }
        //}

        //if (edgeToEdge.Count > 0)
        //{
        //    Gizmos.color = Color.white;
        //    foreach (var kvp in edgeToEdge)
        //    {
        //        if (kvp.Key != null && kvp.Value != null)
        //        {
        //            Gizmos.DrawLine(kvp.Key.position, kvp.Value.position);
        //            Debug.Log("Distance from " + kvp.Key.name + " to " + kvp.Value.name + " : " + Vector3.Distance(kvp.Key.position, kvp.Value.position));
        //        }
        //    }
        //}
    }

    public void FindNeighbors(MeshFilter mf)
    {
        if (vaseEdgePoints.Count > 0 && vaseEdgePoints[0] != null && vasePartNeighbors.Count <= 0)
        {
            GameObject neighborsPoint = new GameObject("Neighbors");
            neighborsPoint.transform.SetParent(mf.transform);

            foreach (GameObject child in vaseEdgePoints)
            {
                Collider[] colliders = Physics.OverlapSphere(child.transform.position, overLapSphereRadius, layerMask);

                if (colliders.Length > 0)
                {
                    foreach (Collider collider in colliders)
                    {
                        if (collider.transform != this.gameObject.transform && collider.transform.GetComponent<vasePartical>() != null)
                        {
                            vasePartical neighbor = collider.transform.GetComponent<vasePartical>();
                          
                            if (!vasePartNeighbors.Contains(neighbor))
                            {
                                GameObject x = new GameObject("Neighbor");

                                x.transform.position = neighbor.transform.position;
                                x.transform.rotation = neighbor.transform.rotation;
                                x.transform.SetParent(neighborsPoint.transform);
                                vasePartNeighbors.Add(neighbor);
                                vasePartNeighborsRequiredPosition.Add(x);
                            }
                            //if (!vaseEdgeToNeighborPart.ContainsKey(child))
                            //{
                            //    float min = float.MaxValue;
                            //    Transform nearestPoint = null;

                            //    foreach (Transform edgePoint in neighbor.vaseEdgePoints)
                            //    {
                            //        float distance = Vector3.Distance(child.transform.position, edgePoint.transform.position);

                            //        if (min > distance)
                            //        {
                            //            min = distance;
                            //            nearestPoint = edgePoint;
                            //        }
                            //    }

                            //    edgeToEdge.Add(child, nearestPoint);
                            //    vaseEdgeToNeighborPart.Add(child, neighbor.vaseParticalPoint);
                            //}
                        }
                    }
                }
            }
        }
    }
}

[CustomEditor(typeof(MeshFilter))]
public class BoundaryEdgeEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        if (GUILayout.Button("Generate Edge Anchors"))
        {
            MeshFilter mf = (MeshFilter)target;
            
            GameObject parent = mf.transform.parent.gameObject;

            for (int i = 0; i < parent.transform.childCount; i++)
            {
                MeshFilter childMf = parent.transform.GetChild(i).GetComponent<MeshFilter>();
                GenerateEdgeAnchors(childMf);
            }      
        }
        
        if (GUILayout.Button("Find Neighbors"))
        {
            MeshFilter mf = (MeshFilter)target;

            GameObject parent = mf.transform.parent.gameObject;

            for (int i = 0; i < parent.transform.childCount; i++)
            {
                MeshFilter childMf = parent.transform.GetChild(i).GetComponent<MeshFilter>();
                childMf.GetComponent<vasePartical>().FindNeighbors(childMf);
                AssignTag(childMf.gameObject, "vasePart_" + i);
            }
        }

        GUI.backgroundColor = Color.red;
        if (GUILayout.Button("Clear all"))
        {
            MeshFilter mf = (MeshFilter)target;

            GameObject parent = mf.transform.parent.gameObject;

            for (int i = 0; i < parent.transform.childCount; i++)
            {
                MeshFilter childMf = parent.transform.GetChild(i).GetComponent<MeshFilter>();
                RemoveTag("vasePart_" + i);
                mf.gameObject.tag = "Untagged";
                clearAll(childMf);
            }
        }
    }
        
    public void GenerateEdgeAnchors(MeshFilter mf)
    {
        mf.GetComponent<vasePartical>().vaseParticalPoint = mf.transform;

        if (mf.GetComponent<vasePartical>().vaseEdgePoints.Count <= 0)
        {
            Mesh mesh = mf.sharedMesh;
            if (mesh == null)
            {
                Debug.LogWarning("Mesh yok: " + mf.name);
                return;
            }

            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;

            Dictionary<(int, int), int> edgeCount = new Dictionary<(int, int), int>();

            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i];
                int b = triangles[i + 1];
                int c = triangles[i + 2];

                AddEdge(edgeCount, a, b);
                AddEdge(edgeCount, b, c);
                AddEdge(edgeCount, c, a);
            }

            GameObject anchors = new GameObject("EdgeAnchors");
            anchors.transform.SetParent(mf.transform);

            foreach (var kvp in edgeCount)
            {
                if (kvp.Value == 1)
                {
                    int v1 = kvp.Key.Item1;
                    int v2 = kvp.Key.Item2;

                    Vector3 worldPos1 = mf.transform.TransformPoint(vertices[v1]);
                    Vector3 worldPos2 = mf.transform.TransformPoint(vertices[v2]);

                    Vector3 midPoint = (worldPos1 + worldPos2) / 2f;

                    GameObject anchor = new GameObject("EdgeAnchor");
                    anchor.transform.position = midPoint;
                    anchor.transform.SetParent(anchors.transform);


                    mf.transform.GetComponent<vasePartical>().vaseEdgePoints.Add(anchor);
                }
            }

            Debug.Log("Edge anchor generation completed for: " + mf.name);
        }
    }

    private void AddEdge(Dictionary<(int, int), int> dict, int a, int b)
    {
        if (a > b) (a, b) = (b, a); 
        var key = (a, b);

        if (dict.ContainsKey(key)) dict[key]++;
        else dict[key] = 1;
    }

    private static void AddTagIfMissing(string tag)
    {
        if (!UnityEditorInternal.InternalEditorUtility.tags.Contains(tag))
        {
            SerializedObject tagManager = new SerializedObject(
                AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty tagsProp = tagManager.FindProperty("tags");

            tagsProp.InsertArrayElementAtIndex(tagsProp.arraySize);
            tagsProp.GetArrayElementAtIndex(tagsProp.arraySize - 1).stringValue = tag;

            tagManager.ApplyModifiedProperties();
            Debug.Log("Tag added: " + tag);
        }
    }

    // this methos maybe have bug. use it carefully.
    private static void RemoveTag(string tag)
    {
        SerializedObject tagManager = new SerializedObject(
            AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty tagsProp = tagManager.FindProperty("tags");

        for (int i = 0; i < tagsProp.arraySize; i++)
        {
            if (tagsProp.GetArrayElementAtIndex(i).stringValue == tag)
            {
                tagsProp.DeleteArrayElementAtIndex(i);
                tagManager.ApplyModifiedProperties();
                Debug.Log("Tag removed: " + tag);
                break;
            }
        }
    }

    private static void AssignTag(GameObject go, string tag)
    {
        AddTagIfMissing(tag);
        go.tag = tag;
    }

    public void clearAll(MeshFilter mf)
    {
        vasePartical vp = mf.GetComponent<vasePartical>();

        vp.vasePartNeighbors.Clear();
        //vp.vaseEdgeToNeighborPart.Clear();
        vp.vaseEdgePoints.Clear();
        //vp.edgeToEdge.Clear();
        vp.vasePartNeighborsRequiredPosition.Clear();
        vp.vaseParticalPoint = null;

        Transform neighborsTransform = mf.transform.Find("Neighbors");
        Transform vaseEdgePoint = mf.transform.Find("EdgeAnchors");

        if (neighborsTransform != null)
        {
            DestroyImmediate(neighborsTransform.gameObject);
        }

        if (vaseEdgePoint != null)
        {
            DestroyImmediate(vaseEdgePoint.gameObject);
        }
    }
}
