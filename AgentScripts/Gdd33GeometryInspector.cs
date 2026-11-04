using System;
using System.Linq;
using UnityEngine;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
public static class Gdd33GeometryInspector
{
 public static string Inspect(){var g=GameObject.Find("Campus Geometry");var ts=g.GetComponentsInChildren<Transform>(true);var rows=ts.Where(t=>t.parent==g.transform||t.name.ToLower().Contains("ground")||t.name.ToLower().Contains("parking")).Select(t=>{var rs=t.GetComponentsInChildren<Renderer>(true);var b=rs.Length==0?new Bounds(t.position,Vector3.zero):rs.Select(r=>r.bounds).Aggregate((a,x)=>{a.Encapsulate(x);return a;});return $"{t.name}|pos={t.position}|localScale={t.localScale}|bounds={b}|children={t.childCount}";});return String.Join("\n",rows);}
}
