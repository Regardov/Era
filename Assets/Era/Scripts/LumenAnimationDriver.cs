using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace Era
{
    // Visual adapter only: Simulation remains the owner of auras, casts and damage.
    [DefaultExecutionOrder(65),DisallowMultipleComponent]
    public sealed class LumenAnimationDriver:MonoBehaviour
    {
        public Animator animator;
        public Transform actorRoot;
        public ArcherClipReference[] clips=Array.Empty<ArcherClipReference>();
        public float walkSpeed=GameData.BaseMoveSpeed,runSpeed=GameData.BaseMoveSpeed*1.25f;
        public bool IsDead=>dead;
        int owner=-1,castSerial=-1,jumpSerial=-1,landSerial=-1;
        float lastHp=-1,speed,crouch;
        bool dead,manual,applied,standing;
        Transform[] changed;Vector3[] positions;Quaternion[] rotations;
        HeroTraversalPose traversal;
        PlayerState presented;
        internal float RobeGather
        {
            get
            {
                if(manual||dead||presented==null)return 0;
                float tuck=presented.grounded?0:
                    Mathf.SmoothStep(0,1,(10.8f-presented.verticalSpeed)/3.2f)*
                    Mathf.SmoothStep(0,1,(presented.verticalSpeed+11)/8);
                return Mathf.Max(crouch,Mathf.Max(tuck,GameData.SlideWeight(presented.slideTime)));
            }
        }
        readonly Dictionary<string,Transform> bones=new Dictionary<string,Transform>();
        public Transform Bone(string name){if(bones.TryGetValue(name,out var found)&&found!=null)return found;foreach(var t in GetComponentsInChildren<Transform>(true))if(t.name==name){bones[name]=t;return t;}return null;}
        void Awake(){Bind();Stand();}
        void Bind()
        {
            if(animator==null)animator=GetComponent<Animator>();
            if(actorRoot==null)actorRoot=GetComponentInParent<HeroMotion>()?.transform??transform;
            animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;animator.updateMode=AnimatorUpdateMode.UnscaledTime;
            if(changed!=null)return;
            traversal=new HeroTraversalPose(GetComponentInParent<HeroMotion>());
            changed=new[]{"Pelvis","Spine","Head","UpperArm.L","UpperArm.R","Thigh.L","Shin.L","Foot.L","Thigh.R","Shin.R","Foot.R"}.Select(Bone).ToArray();
            positions=new Vector3[changed.Length];rotations=new Quaternion[changed.Length];
        }
        public void Stand()
        {
            Bind();Restore();presented=null;manual=false;dead=false;owner=-1;lastHp=-1;speed=crouch=0;
            if(standing)return;standing=true;
            animator.enabled=true;animator.speed=1;animator.SetFloat("Speed",0);animator.SetFloat("LocomotionRate",1);
            animator.SetBool("IsGrounded",true);animator.SetBool("AuraChannel",false);animator.Play("Locomotion",0,0);
        }
        public void Present(PlayerState p)
        {
            Bind();manual=false;standing=false;
            var app=GameApp.Instance;bool paused=app!=null&&app.WorldPaused;animator.speed=paused?0:1;if(paused)return;
            // Share the fixed-tick interpolation used by the camera, including 150+ FPS.
            if(app!=null&&app.IsHost&&ReferenceEquals(p,app.LocalPlayer))actorRoot.position=app.LocalPresentationPosition(p);
            bool arriving=owner!=p.id;owner=p.id;
            if(arriving){castSerial=p.castSerial;jumpSerial=p.jumpSerial;landSerial=p.landSerial;lastHp=p.hp;}
            if(dead&&!p.downed){Stand();owner=p.id;castSerial=p.castSerial;jumpSerial=p.jumpSerial;landSerial=p.landSerial;}
            animator.enabled=true;presented=p;
            float target=Vector3.ProjectOnPlane(p.velocity,Vector3.up).magnitude;
            speed=PresentationMotion.Damp(speed,p.grounded?target:0,12,PresentationMotion.Delta);
            crouch=PresentationMotion.Damp(crouch,p.crouching&&p.grounded?1:0,14,PresentationMotion.Delta);
            animator.SetFloat("Speed",speed);
            float gait=target<=walkSpeed*1.1f?Mathf.Clamp(target/walkSpeed,.6f,1.05f):Mathf.Clamp(target/runSpeed,.95f,1.25f);
            animator.SetFloat("LocomotionRate",target<.05f?1:gait);
            animator.SetBool("IsGrounded",p.grounded);animator.SetFloat("VerticalSpeed",p.verticalSpeed);
            animator.SetBool("AuraChannel",!p.downed&&p.grounded&&target<.08f&&p.auraSurge>0);
            if(p.downed&&!dead){animator.SetTrigger("Death");dead=true;}
            if(!dead)
            {
                if(p.jumpSerial!=jumpSerial)animator.SetTrigger("Jump");
                if(p.castSerial!=castSerial)animator.SetTrigger("Cast");
                else if(lastHp>=0&&p.hp<lastHp-.01f)animator.SetTrigger("Hit");
            }
            castSerial=p.castSerial;jumpSerial=p.jumpSerial;landSerial=p.landSerial;lastHp=p.hp;
        }
        void Update(){if(GameApp.Instance?.WorldPaused!=true)Restore();}
        void LateUpdate()
        {
            if(manual||dead||presented==null||GameApp.Instance?.WorldPaused==true)return;
            for(int i=0;i<changed.Length;i++){positions[i]=changed[i].localPosition;rotations[i]=changed[i].localRotation;}
            applied=true;
            traversal.Apply(presented,crouch,PresentationMotion.Delta,
                animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion")?0:1);
        }
        void Restore(){if(!applied)return;for(int i=0;i<changed.Length;i++){changed[i].localPosition=positions[i];changed[i].localRotation=rotations[i];}applied=false;}
        public void ApplyCrouch(float blend)
        {
            Bind();var lf=Bone("Foot.L");var rf=Bone("Foot.R");var l=lf.position;var rr=rf.position;var lq=lf.rotation;var rq=rf.rotation;
            Bone("Pelvis").position+=actorRoot.TransformVector(new Vector3(0,-.24f,-.08f)*Mathf.Clamp01(blend));
            ArmPoseIK.Solve(Bone("Thigh.L"),Bone("Shin.L"),lf,l,Bone("Thigh.L").position+actorRoot.forward);
            ArmPoseIK.Solve(Bone("Thigh.R"),Bone("Shin.R"),rf,rr,Bone("Thigh.R").position+actorRoot.forward);
            lf.rotation=lq;rf.rotation=rq;
        }
        public void SampleClip(string name,float time)
        {
            Bind();Restore();manual=true;animator.enabled=false;
            var clip=clips.First(c=>c.name==name).clip;clip.SampleAnimation(gameObject,Mathf.Clamp(time,0,clip.length));
        }
    }
}
