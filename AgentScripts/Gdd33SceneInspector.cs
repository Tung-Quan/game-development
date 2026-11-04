using System;
using System.Linq;
using UnityEngine;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;
using HelmetHustle;
public static class Gdd33SceneInspector
{
    public static string Inspect()
    {
        var scene = SceneManager.GetActiveScene();
        var roots = scene.GetRootGameObjects().Select(go => new {
            name = go.name,
            pos = go.transform.position,
            childCount = go.transform.childCount,
            bounds = BoundsFor(go)
        }).ToArray();
        var interactables = UnityEngine.Object.FindObjectsByType<CampusInteractable>(FindObjectsSortMode.None)
            .Select(x => new {x.id, kind=x.interaction.ToString(), x.label, pos=x.transform.position, active=x.gameObject.activeInHierarchy}).ToArray();
        var guards = UnityEngine.Object.FindObjectsByType<CampusGuard>(FindObjectsSortMode.None)
            .Select(x=>new {name=x.name,pos=x.transform.position,route=x.patrolPoints==null?0:x.patrolPoints.Length}).ToArray();
        var bounds = roots.Where(x=>x.bounds.size.sqrMagnitude>0).Select(x=>x.bounds).Aggregate((a,b)=>{a.Encapsulate(b);return a;});
        return JsonUtility.ToJson(new Wrapper{scene=scene.path,roots=roots.Select(x=>x.name).ToArray(),interactables=interactables.Length,guardCount=guards.Length,guardInfo=String.Join("; ",guards.Select(x=>$"{x.name}@{x.pos} route={x.route}")),rootInfo=String.Join("; ",roots.Select(x=>$"{x.name}@{x.pos} bounds={x.bounds}")),totalBounds=bounds});
    }
    static Bounds BoundsFor(GameObject go)
    {
        var rs=go.GetComponentsInChildren<Renderer>(true);
        if(rs.Length==0)return new Bounds(go.transform.position,Vector3.zero);
        var b=rs[0].bounds; foreach(var r in rs.Skip(1))b.Encapsulate(r.bounds); return b;
    }
    [Serializable] class Wrapper { public string scene; public string[] roots; public int interactables,guardCount; public string guardInfo,rootInfo; public Bounds totalBounds; }
}
