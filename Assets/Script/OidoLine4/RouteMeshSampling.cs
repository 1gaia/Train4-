using System.Collections.Generic;
using UnityEngine;

namespace LineFour.Oido
{
    internal static class RouteMeshSampling
    {
        internal static float[] Rows(float from,float to,float step)
        {
            var rows=new List<float>{from};
            for(int i=Mathf.CeilToInt(from/step);i*step<to-.0001f;i++)
                if(i*step>from+.0001f)rows.Add(i*step);
            rows.Add(to);
            return rows.ToArray();
        }
    }
}
