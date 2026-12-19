using UnityEngine;
namespace Era
{
    public sealed class HazardPresentation:MonoBehaviour
    {
        LineRenderer progress,boundary;
        float duration;
        public void Present(HazardState h)
        {
            if(progress==null)
            {
                boundary=GetComponent<LineRenderer>();
                var go=new GameObject("Attack countdown / exact boundary");go.transform.SetParent(transform,false);progress=go.AddComponent<LineRenderer>();progress.sharedMaterial=PresentationFx.SharedMaterial;progress.useWorldSpace=false;progress.positionCount=0;progress.widthMultiplier=.16f;duration=Mathf.Max(.01f,h.delay);
            }
            progress.enabled=!h.triggered;
            if(h.triggered)return;
            float charge=1-Mathf.Clamp01(h.delay/duration);Color c=Color.Lerp(new Color(1,.76f,.24f,.95f),new Color(1,.95f,.73f,1),charge);progress.startColor=progress.endColor=c;
            // ArenaView has already sampled the terrain at the exact hit radius.
            int previous=progress.positionCount;
            int count=1+Mathf.FloorToInt(charge*boundary.positionCount);
            if(count==previous)return;
            progress.positionCount=count;
            for(int i=previous;i<count;i++)
                progress.SetPosition(i,boundary.GetPosition(i%boundary.positionCount)+Vector3.up*.025f);
        }
    }
}
