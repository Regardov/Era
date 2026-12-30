using UnityEngine;

namespace Era
{
    // An additive pass on the freshly sampled clip. Work in actor space so the
    // three skeletons can keep their own bind axes, limb lengths and hand grips.
    public sealed class HeroTraversalPose
    {
        readonly HeroMotion hero;
        readonly Transform root;
        // Capture writes the sampled ankle position and orientation into each
        // value. A readonly field would discard these writes on a defensive copy.
        Leg left,right;
        int previousLand=-1;
        float landing,fallSpeed;
        float phase,focus,release,idle;
        int previousCast=-1;
        struct Leg
        {
            public Transform thigh,knee,foot;
            public Quaternion sole;
            public float side,height;
            public Vector3 position;
            public Quaternion rotation;

            public Leg(Transform root,Transform thigh,Transform knee,Transform foot,float heel)
            {
                this.thigh=thigh;this.knee=knee;this.foot=foot;
                side=Mathf.Sign(root.InverseTransformPoint(thigh.position).x);
                sole=Quaternion.Inverse(root.rotation)*foot.rotation;
                height=heel;position=default;rotation=default;
            }
            public void Capture(Transform root)
            {
                position=root.InverseTransformPoint(foot.position);
                rotation=foot.rotation;
            }
        }

        public HeroTraversalPose(HeroMotion hero)
        {
            this.hero=hero;
            if(hero==null||hero.hips==null||hero.spine==null)return;
            root=hero.transform;
            Transform Foot(bool l)
            {
                if(hero.archer!=null)return l?hero.archer.leftFoot:hero.archer.rightFoot;
                if(hero.lumen!=null)return hero.lumen.Bone(l?"Foot.L":"Foot.R");
                return hero.skeletal?.Bone(l?"foot.l":"foot.r");
            }
            var lf=Foot(true);var rf=Foot(false);
            if(lf==null||rf==null||hero.leftThigh==null||hero.rightThigh==null||
                hero.leftKnee==null||hero.rightKnee==null)return;
            float heel=hero.skeletal!=null?.14f:Mathf.Clamp(root.InverseTransformPoint(lf.position).y,.09f,.16f);
            left=new Leg(root,hero.leftThigh,hero.leftKnee,lf,heel);
            right=new Leg(root,hero.rightThigh,hero.rightKnee,rf,heel);
        }

        public void Apply(PlayerState player,float crouch,float dt,float upperWeight=0)
        {
            if(player==null||player.downed||player.eliminated||left.foot==null||right.foot==null)return;
            float slide=player.grounded?GameData.SlideWeight(player.slideTime):0;
            if(!player.grounded)
            {
                landing=0;
                fallSpeed=Mathf.Max(0,-player.verticalSpeed);
            }
            else if(previousLand>=0&&previousLand!=player.landSerial)landing=.24f;
            previousLand=player.landSerial;
            landing=Mathf.Max(0,landing-dt);
            float impact=Mathf.SmoothStep(0,1,(.24f-landing)/.065f)*Mathf.SmoothStep(0,1,landing/.175f)
                         *Mathf.Lerp(.48f,1,Mathf.InverseLerp(3,13,fallSpeed));
            crouch=Mathf.Clamp01(crouch);
            // The authored takeoff extends the trailing leg. Fold the lead
            // knee on ascent, then reach for the ground again on descent.
            float air=player.grounded||player.dashTime>0?0:
                Mathf.SmoothStep(0,1,(10.8f-player.verticalSpeed)/3.2f)*Mathf.SmoothStep(0,1,(player.verticalSpeed+11)/8);
            Expression(player,dt,upperWeight,slide);
            float planted=Mathf.Max(crouch,impact);
            if(Mathf.Max(Mathf.Max(planted,slide),air)<.001f)return;
            left.Capture(root);right.Capture(root);
            var pelvis=root.InverseTransformPoint(hero.hips.position);
            pelvis+=new Vector3(0,-.315f,-.115f)*crouch+new Vector3(0,-.105f,-.035f)*(impact*(1-crouch));
            // The coats have different lengths below the seat. Set clearance
            // before leg IK so the trailing foot stays planted in either outfit.
            float seat=hero.skeletal!=null?.534f:hero.archer!=null?.494f:.43f;
            pelvis=Vector3.Lerp(pelvis,new Vector3(-left.side*.045f,seat,-.115f),slide);
            hero.hips.position=root.TransformPoint(pelvis);

            float free=1-Mathf.Clamp01(upperWeight);
            float lean=Mathf.Lerp(crouch*18+impact*8+air*5,-17,slide)*Mathf.Lerp(.35f,1,free);
            float twist=left.side*slide*15*free;
            hero.spine.rotation=Quaternion.AngleAxis(twist,root.up)*Quaternion.AngleAxis(lean,root.right)*hero.spine.rotation;
            if(hero.head!=null)hero.head.rotation=Quaternion.AngleAxis(-.8f*lean,root.right)*Quaternion.AngleAxis(-twist,root.up)*hero.head.rotation;
            Balance(hero.leftArm,hero.leftElbow,left.side,true,slide*free,air*free);
            Balance(hero.rightArm,hero.rightElbow,right.side,false,slide*free,air*free);
            Solve(left,true,crouch,impact,slide,air);
            Solve(right,false,crouch,impact,slide,air);
        }

        // Layer the breath and glance over sampled transforms only. Preserve
        // the spine when a weapon or authored spell needs the shoulders.
        void Expression(PlayerState player,float dt,float upperWeight,float slide)
        {
            if(hero.head==null)return;
            float seed=(int)player.hero*1.72f;
            phase=Mathf.Repeat(phase+Mathf.Max(0,dt)*(1.65f+.09f*(int)player.hero),Mathf.PI*32);
            bool ritual=player.chargingShrine>=0;
            float free=1-Mathf.Clamp01(upperWeight+8*player.weaponPoseTime);
            float calm=player.grounded&&!ritual?1-Mathf.Clamp01(player.velocity.magnitude/2.5f):0;
            idle=PresentationMotion.Damp(idle,calm,6,dt);
            focus=PresentationMotion.Damp(focus,ritual?1:0,7,dt);
            if(previousCast>=0&&previousCast!=player.castSerial)release=.32f;
            previousCast=player.castSerial;
            release=Mathf.Max(0,release-dt);
            float recoil=Mathf.SmoothStep(0,1,(.32f-release)/.075f)*Mathf.SmoothStep(0,1,release/.245f);
            float resting=idle*free*(1-slide)*(1-Mathf.Clamp01(8*player.castTime));
            float breath=Mathf.Sin(phase+seed)*resting;
            float glance=Mathf.Sin(.5f*phase+seed)*Mathf.SmoothStep(.0f,1,Mathf.Sin(.3125f*phase))*resting;
            float incline=breath*1.35f+focus*4*free;
            hero.spine.rotation=Quaternion.AngleAxis(incline,root.right)*hero.spine.rotation;
            float pitch=-.66f*incline+4.5f*focus-3.85f*recoil;
            hero.head.rotation=Quaternion.AngleAxis(pitch,root.right)*Quaternion.AngleAxis(6.5f*glance,root.up)*hero.head.rotation;
        }

        void Balance(Transform arm,Transform hand,float side,bool lead,float slide,float air)
        {
            if(arm==null||hand==null)return;
            var vector=hand.position-arm.position;
            if(vector.sqrMagnitude<.001f)return;
            var target=hero.archer!=null&&lead
                ? root.TransformDirection(new Vector3(side*.83f,-.23f,-.6f))
                : root.TransformDirection(new Vector3(side*.58f,-.82f,lead?-.6f:.55f));
            var swing=Quaternion.AngleAxis((lead?12:-14)*air,root.right);
            arm.rotation=Quaternion.Slerp(swing,Quaternion.FromToRotation(vector,target),slide*.86f)*arm.rotation;
        }

        void Solve(Leg leg,bool lead,float crouch,float impact,float slide,float air)
        {
            var hip=root.InverseTransformPoint(leg.thigh.position);
            var knee=root.InverseTransformPoint(leg.knee.position);
            float length=Vector3.Distance(hip,knee)+Vector3.Distance(knee,root.InverseTransformPoint(leg.foot.position));
            var goal=leg.position;
            var squat=new Vector3(leg.side*.18f,leg.height+Mathf.Clamp(goal.y-leg.height,0,.065f),Mathf.Clamp(goal.z,-.21f,.24f));
            goal=Vector3.Lerp(goal,squat,crouch);
            goal.y=Mathf.Lerp(goal.y,leg.height,impact);
            var tuck=hip+length*(lead?new Vector3(leg.side*.045f,-.52f,.21f):new Vector3(leg.side*.085f,-.64f,-.48f));
            goal=Vector3.Lerp(goal,tuck,air*.78f);
            float heel=leg.height+(lead?.018f:0);
            float reach=length*.978f;
            float extension=Mathf.Sqrt(Mathf.Max(0,reach*reach-(hip.y-heel)*(hip.y-heel)));
            var skid=lead?new Vector3(hip.x+leg.side*.065f,heel,hip.z+extension):new Vector3(leg.side*.32f,heel,hip.z+.15f);
            goal=Vector3.Lerp(goal,skid,slide);
            // Blend knee poles as well as ankles so fading the IK layer out
            // hands control back to the exact knee plane of the sampled clip.
            var pole=new Vector3(leg.side*.17f,.08f,1);
            pole=Vector3.Lerp(pole,new Vector3(leg.side*(lead?.11f:.68f),.77f,.7f),slide);
            var axis=(goal-hip).normalized;
            var original=Vector3.ProjectOnPlane(knee-hip,axis).normalized;
            var bend=Vector3.Lerp(original,pole,Mathf.Max(Mathf.Max(crouch,impact),Mathf.Max(slide,air)));
            ArmPoseIK.Solve(leg.thigh,leg.knee,leg.foot,root.TransformPoint(goal),leg.thigh.position+root.TransformDirection(bend));
            var sole=root.rotation*leg.sole;
            var rotation=Quaternion.Slerp(leg.rotation,sole,Mathf.Max(crouch,impact));
            rotation=Quaternion.Slerp(rotation,Quaternion.AngleAxis(lead?9:32,root.right)*sole,air*.7f);
            var glide=Quaternion.AngleAxis(leg.side*(lead?5:28),root.up)*Quaternion.AngleAxis(lead?-21:0,root.right)*sole;
            leg.foot.rotation=Quaternion.Slerp(rotation,glide,slide);
        }
    }
}
