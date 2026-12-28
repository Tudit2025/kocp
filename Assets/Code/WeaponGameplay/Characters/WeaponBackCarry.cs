using Kocp.ProceduralAnimation;
using UnityEngine;

namespace Kocp.WeaponGameplay
{
    // Visual attachment only: never writes bones, ammunition, or the equipped instance.
    [DefaultExecutionOrder(1400)]
    [DisallowMultipleComponent]
    public sealed class WeaponBackCarry : MonoBehaviour
    {
        public GameWeaponController Weapons;
        [Tooltip("Fixed chest-space mount shared by all outfits. Z is the nearest weapon surface, not the mesh centre.")]
        public Vector3 PrimaryOffset=new Vector3(-.18f,-.07f,-.11f);
        public Vector3 HeavyOffset=new Vector3(.18f,-.06f,-.11f);
        [Range(-10,10)] public float PrimaryTilt,HeavyTilt;
        [SerializeField, HideInInspector] GameObject[] visuals=new GameObject[2];
        [SerializeField, HideInInspector] int[] indices={-1,-1};
        [SerializeField, HideInInspector] Bounds[] bounds=new Bounds[2];
        public GameObject VisualAt(int slot)=>slot==0?visuals[0]:slot==2?visuals[1]:null;

        void OnEnable(){if(!Weapons)Weapons=GetComponent<GameWeaponController>();}
        void LateUpdate()=>Refresh();
        public void Refresh()
        {
            if(!Weapons||!Weapons.isActiveAndEnabled||!Weapons.Animation||!Weapons.Animation.Rig)
            {Hide();return;}
            Weapons.Initialize();
            var rig=Weapons.Animation.Rig;
            if(!rig.HasBone(BoneId.Chest)){Hide();return;}
            var chest=rig[BoneId.Chest];
            Quaternion frame=chest.Transform.rotation*Quaternion.Inverse(chest.ModelRotation);
            for(int i=0;i<2;i++)
            {
                int index=Weapons.SlotIndex(i==0?0:2);
                if(index!=indices[i])
                {
                    Release(i);indices[i]=index;
                    if(index>=0)
                    {
                        var prefab=Weapons.Catalog.weapons[index].visualPrefab;
                        visuals[i]=Instantiate(prefab,rig.transform);visuals[i].name="BackCarry_"+Weapons.Catalog.weapons[index].id;
                        WeaponAttachmentVisuals.Create(Weapons.StateAt(index).Definition,visuals[i].transform);
                        foreach(var c in visuals[i].GetComponentsInChildren<Collider>(true))c.enabled=false;
                        foreach(var t in visuals[i].GetComponentsInChildren<Transform>(true))t.gameObject.layer=2;
                        var weaponRig=visuals[i].GetComponent<WeaponRig>();if(weaponRig)weaponRig.enabled=false;
                        bounds[i]=LocalBounds(visuals[i]);
                    }
                }
                var visual=visuals[i];if(!visual)continue;
                bool inHands=index==Weapons.CurrentIndex&&Weapons.Animation.Weapon&&Weapons.Animation.Weapon.Visual&&Weapons.Animation.Weapon.Visual.activeInHierarchy;
                // Wait until the held visual disappears, including holster blends and throws.
                bool visible=!inHands;
                visual.SetActive(visible);if(!visible)continue;
                float tilt=Mathf.Clamp(i==0?PrimaryTilt:HeavyTilt,-10,10);
                Vector3 direction=Quaternion.AngleAxis(tilt,Vector3.forward)*Vector3.up;
                // Weapon +Z follows the torso upward. Weapon -Y (magazine/grips) points
                // behind the character; +Y (sights/top) faces the back, never inverted.
                Quaternion orientation=Quaternion.LookRotation(direction,Vector3.forward);
                Quaternion rotation=frame*orientation;
                Vector3 extents=bounds[i].extents;
                float frontExtent=Mathf.Abs((orientation*Vector3.right).z)*extents.x+
                    Mathf.Abs((orientation*Vector3.up).z)*extents.y+Mathf.Abs((orientation*Vector3.forward).z)*extents.z;
                Vector3 offset=(i==0?PrimaryOffset:HeavyOffset)-Vector3.forward*frontExtent;
                Vector3 at=chest.Transform.position+frame*offset;
                visual.transform.SetPositionAndRotation(at-rotation*bounds[i].center,rotation);
                Vector3 parentScale=visual.transform.parent.lossyScale;
                visual.transform.localScale=new Vector3(1/parentScale.x,1/parentScale.y,1/parentScale.z);
            }
        }
        static Bounds LocalBounds(GameObject visual)
        {
            Bounds bounds=default;bool first=true;
            foreach(var filter in visual.GetComponentsInChildren<MeshFilter>())
            {
                if(!filter.sharedMesh)continue;var b=filter.sharedMesh.bounds;
                Matrix4x4 matrix=visual.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
                {
                    Vector3 point=matrix.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z)));
                    if(first){bounds=new Bounds(point,Vector3.zero);first=false;}else bounds.Encapsulate(point);
                }
            }
            return bounds;
        }
        void Hide(){foreach(var visual in visuals)if(visual)visual.SetActive(false);}
        void Release(int i)
        {
            if(visuals[i]){visuals[i].SetActive(false);if(Application.isPlaying)Destroy(visuals[i]);else DestroyImmediate(visuals[i]);}
            visuals[i]=null;indices[i]=-1;
        }
        void OnDisable()=>Hide();
        void OnDestroy(){for(int i=0;i<2;i++)Release(i);}
    }
}
