using UnityEngine;

namespace Era
{
    // Keep the authored skeletal clips, but remap their pose to adult proportions after animation.
    [DefaultExecutionOrder(70)]
    public sealed class HumanRigShape:MonoBehaviour
    {
        public Transform[] bones;
        public Vector3[] originalLocalPositions;
        public Vector3[] shapedLocalPositions;
        public bool extendForearms;
        public bool plantFeet;
        public float footHeight=.14f;
        Transform leftFoot,rightFoot,pelvis;
        Vector3[] targets;
        Quaternion leftSole,rightSole;
        bool solesBound,positionsReset,stanceApplied;
        HeroTraversalPose traversal;
        Transform[] stanceBones;
        Quaternion[] stanceRotations;
        public static Vector3 Shape(Vector3 point,bool head=false,bool halo=false)
        {
            float y=head?1.85f+(point.y-1.3f)*.32f:point.y<.6f?point.y*1.8f:point.y<1.3f?1.08f+(point.y-.6f)*1.1f:1.85f+(point.y-1.3f)*.32f;
            return new Vector3(point.x*(halo?.60f:head?.30f:.78f),y,point.z*(halo?.60f:head?.26f:.85f));
        }
        public static bool HeadBone(Transform bone)
        {for(var t=bone;t!=null;t=t.parent)if(t.name=="head")return true;return false;}
        public static Vector3 BonePosition(Transform root,Transform bone,bool extend)
        {
            var point=Shape(root.InverseTransformPoint(bone.position),HeadBone(bone));
            if(extend)for(var t=bone;t!=null&&t!=root;t=t.parent)
            {
                if(t.name!="hand.l"&&t.name!="hand.r")continue;
                var wrist=Shape(root.InverseTransformPoint(t.position));var elbow=Shape(root.InverseTransformPoint(t.parent.position));
                point+=(wrist-elbow).normalized*.17f;break;
            }
            return point;
        }
        void Update()
        {
            positionsReset=false;
            if(bones==null||GameApp.Instance?.WorldPaused==true||GetComponent<SkeletalActor>()?.PoseFrozen==true)return;
            if(stanceApplied)
            {
                for(int i=0;i<stanceBones.Length;i++)if(stanceBones[i]!=null)stanceBones[i].localRotation=stanceRotations[i];
                stanceApplied=false;
            }
            for(int i=0;i<bones.Length;i++)bones[i].localPosition=originalLocalPositions[i];
            positionsReset=true;
        }
        void LateUpdate()
        {
            // Apply exactly once to a fresh animation pose. Freeze may begin/end between
            // Update and LateUpdate; reapplying to an already shaped hip doubles its offset.
            if(bones==null||!positionsReset)return;
            positionsReset=false;
            ApplyPose();
            var actor=GetComponent<SkeletalActor>();
            if(plantFeet&&actor?.GroundedPose==true)PlantFeet();
            if(traversal!=null&&actor?.Presented!=null&&!actor.Presented.downed)
            {
                for(int i=0;i<stanceBones.Length;i++)if(stanceBones[i]!=null)stanceRotations[i]=stanceBones[i].localRotation;
                stanceApplied=true;
                var p=actor.Presented;
                traversal.Apply(p,actor.CrouchBlend,ActorMotionMath.Delta,p.weaponPoseTime>0?1:0);
                if(p.hero==Hero.Echo && !p.eliminated)
                {
                    // Rest the elbows beside the coat. Fade the correction out for casting and locomotion.
                    float free=p.chargingShrine>=0?0:1-Mathf.Clamp01(10*Mathf.Max(p.weaponPoseTime,p.castTime,p.dashTime));
                    float rest=free*(1-Mathf.Clamp01(p.velocity.magnitude/4))*(p.grounded?1:0);
                    elbowEase=PresentationMotion.Damp(elbowEase,rest,rest<elbowEase?30:10,ActorMotionMath.Delta);
                    RelaxArm(stanceBones[2],elbowEase*free);
                    RelaxArm(stanceBones[3],elbowEase*free);
                }
            }
            else if(plantFeet&&actor?.GroundedPose==true)ApplyCrouch(actor.CrouchBlend);
        }
        void RelaxArm(Transform arm,float weight)
        {
            if(weight<=0 || arm==null)return;
            var elbow=arm.name=="upperarm.l"?leftElbow:rightElbow;
            if(elbow==null)return;
            float side=Mathf.Sign(transform.InverseTransformPoint(arm.position).x);
            var target=transform.TransformDirection(new Vector3(side*.29f,-1,-.04f));
            var rotate=Quaternion.FromToRotation(elbow.position-arm.position,target);
            arm.rotation=Quaternion.Slerp(Quaternion.identity,rotate,weight*.83f)*arm.rotation;
            var hand=arm==stanceBones[2]?leftWrist:rightWrist;
            if(hand==null)return;
            var forearm=transform.TransformDirection(new Vector3(side*.04f,-1,.27f));
            var bend=Quaternion.FromToRotation(hand.position-elbow.position,forearm);
            elbow.rotation=Quaternion.Slerp(Quaternion.identity,bend,weight*.72f)*elbow.rotation;
        }
        Transform leftElbow,rightElbow,leftWrist,rightWrist;
        float elbowEase;

        public void PlantFeet(float crouch=0)
        {
            if(!plantFeet||bones==null)return;
            if(leftFoot==null)foreach(var bone in bones)
            {if(bone.name=="foot.l")leftFoot=bone;else if(bone.name=="foot.r")rightFoot=bone;else if(bone.name=="hips")pelvis=bone;}
            if(leftFoot==null||rightFoot==null||pelvis==null)return;
            float lowest=Mathf.Min(transform.InverseTransformPoint(leftFoot.position).y,transform.InverseTransformPoint(rightFoot.position).y);
            pelvis.position+=transform.TransformVector(Vector3.up*Mathf.Clamp(footHeight-lowest,-.45f,.65f));
        }
        void Awake()
        {
            var actor=GetComponent<SkeletalActor>();
            var l=actor?.Bone("foot.l");var r=actor?.Bone("foot.r");
            var hero=GetComponentInParent<HeroMotion>();
            if(hero!=null&&hero.skeletal==actor&&actor!=null)
            {
                traversal=new HeroTraversalPose(hero);
                leftElbow=actor.Bone("lowerarm.l");rightElbow=actor.Bone("lowerarm.r");
                leftWrist=actor.Bone("hand.l");rightWrist=actor.Bone("hand.r");
                stanceBones=new[]{hero.spine,hero.head,hero.leftArm,hero.rightArm,hero.leftThigh,hero.leftKnee,l,hero.rightThigh,hero.rightKnee,r,leftElbow,rightElbow};
                stanceRotations=new Quaternion[stanceBones.Length];
            }
            if(l!=null&&r!=null){leftSole=Quaternion.Inverse(transform.rotation)*l.rotation;rightSole=Quaternion.Inverse(transform.rotation)*r.rotation;solesBound=true;}
        }
        public void ApplyCrouch(float blend)
        {
            blend=Mathf.Clamp01(blend);if(blend<=0||!plantFeet)return;
            var actor=GetComponent<SkeletalActor>();if(actor==null||leftFoot==null||rightFoot==null||pelvis==null)return;
            Vector3 left=transform.InverseTransformPoint(leftFoot.position),right=transform.InverseTransformPoint(rightFoot.position);
            // Retain the walk cycle's small stride, but keep both ankles on the floor.
            left=Vector3.Lerp(left,new Vector3(-.18f,footHeight,Mathf.Clamp(left.z,-.16f,.20f)),blend);
            right=Vector3.Lerp(right,new Vector3(.18f,footHeight,Mathf.Clamp(right.z,-.16f,.20f)),blend);
            var lRotation=leftFoot.rotation;var rRotation=rightFoot.rotation;
            pelvis.position+=transform.TransformVector(new Vector3(0,-.28f*blend,-.12f*blend));
            actor.spine.rotation=Quaternion.AngleAxis(14*blend,transform.right)*actor.spine.rotation;
            SolveLeg(actor.leftThigh,actor.leftKnee,leftFoot,transform.TransformPoint(left));
            SolveLeg(actor.rightThigh,actor.rightKnee,rightFoot,transform.TransformPoint(right));
            leftFoot.rotation=solesBound?Quaternion.Slerp(lRotation,transform.rotation*leftSole,blend):lRotation;
            rightFoot.rotation=solesBound?Quaternion.Slerp(rRotation,transform.rotation*rightSole,blend):rRotation;
        }
        void SolveLeg(Transform thigh,Transform knee,Transform foot,Vector3 target)
        {
            var hip=thigh.position;float upper=Vector3.Distance(hip,knee.position),lower=Vector3.Distance(knee.position,foot.position);
            var delta=target-hip;float distance=Mathf.Clamp(delta.magnitude,.01f,upper+lower-.0001f);var axis=delta.normalized;
            var forward=Vector3.ProjectOnPlane(transform.forward,axis).normalized;
            float along=(upper*upper-lower*lower+distance*distance)/(2*distance);
            var joint=hip+axis*along+forward*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
            thigh.rotation=Quaternion.FromToRotation(knee.position-hip,joint-hip)*thigh.rotation;
            knee.rotation=Quaternion.FromToRotation(foot.position-knee.position,target-knee.position)*knee.rotation;
        }
        public void ApplyPose()
        {
            if(shapedLocalPositions!=null&&shapedLocalPositions.Length==bones.Length)
            {
                // Retarget local bind lengths. Global height remapping scaled crouching heads
                // differently from the torso and opened a gap at the neck.
                for(int i=0;i<bones.Length;i++)
                {var delta=bones[i].localPosition-originalLocalPositions[i];bones[i].localPosition=shapedLocalPositions[i]+(bones[i].name=="hips"?delta:Vector3.zero);}
                return;
            }
            targets??=new Vector3[bones.Length];
            for(int i=0;i<bones.Length;i++)targets[i]=BonePosition(transform,bones[i],extendForearms);
            for(int i=0;i<bones.Length;i++)bones[i].position=transform.TransformPoint(targets[i]);
        }
    }
}
