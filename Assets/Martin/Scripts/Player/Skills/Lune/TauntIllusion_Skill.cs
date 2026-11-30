using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(menuName = "Player/Skills/Lune/Taunt Illusion")]
public class TauntIllusion_Skill : Skill
{
    [Header("Projection")]
    [SerializeField] GameObject objectToPlace;
    [SerializeField] private GameObject projectionObject;
    GameObject projectionObjectSave;
    private HashSet<Vector3> occupiedPositions = new HashSet<Vector3>();
    bool exist = false;
    [SerializeField] private Vector3 projectionOffset;
    [SerializeField] private Material projectionMat;
    public override void ExecuteSkill(PlayerControl player, Vector3 targetPoint, Vector3 lockTargetPos)
    {
        PlaceObject(player);
    }

    public override void CreateProjection(PlayerControl player)
    {
        projectionObjectSave = Instantiate(projectionObject);
    }
    public override void UpdateProjectionPosition(PlayerControl player, Vector3 targetPoint, Vector3 lockTargetPos)
    {
        if (projectionObjectSave == null) return;
        Vector3 point = player.transform.position + player.Model.right * projectionOffset.x + player.Model.up * projectionOffset.y + player.Model.forward * projectionOffset.z;


        projectionObjectSave.transform.position = point;
        projectionObjectSave.transform.rotation = player.Model.rotation;
        if (occupiedPositions.Contains(point))
        {
            //SetProjectionColor(Color.red);
        }

        else
        {
            //SetProjectionColor(new Color(1f, 1f, 1f, 0.3f));                
        }
        if (!player._Stats.CanConsume(statsType, cost))
        {
            DestroyProjectionObject();
        }

    }
    void SetProjectionColor(Color color)
    {
        Renderer[] renderers = projectionObjectSave.GetComponentsInChildren<Renderer>();
        foreach (Renderer renderer in renderers)
        {
            renderer.sharedMaterial = projectionMat;
        }
    }
    void PlaceObject(PlayerControl player)
    {
        Vector3 placementPosition = player.transform.position + player.Model.right * projectionOffset.x + player.Model.up * projectionOffset.y + player.Model.forward * projectionOffset.z;
        if (!occupiedPositions.Contains(placementPosition))
        {
            var prefab = Instantiate(objectToPlace, placementPosition, player.Model.rotation);
            occupiedPositions.Add(placementPosition);
            DestroyObject(placementPosition, prefab);
            exist = true;
            DestroyProjectionObject();
        }
    }
    public override void DestroyProjectionObject()
    {
        if (projectionObjectSave != null) Destroy(projectionObjectSave);
    }
    void DestroyObject(Vector3 placementPosition, GameObject prefab)
    {
        occupiedPositions.Remove(placementPosition);
        Destroy(prefab, 6);
    }
}
