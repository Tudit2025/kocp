using System;
using UnityEngine;

namespace Kocp.Weapons.Editor
{
    // Reference-informed game meshes. Coordinates are millimetres along the side silhouette;
    // depth, rods, openings, limbs and cams are real geometry, never photographic surfaces.
    public static class Slot23WeaponRecipes
    {
        public static void Build(WeaponGeometry g)
        {
            switch(g.item.id)
            {
                case "glock18":Glock18(g);break;
                case "m9a3":Beretta(g);break;
                case "sw686":Revolver(g);break;
                case "m72":Launcher(g,false);break;
                case "nlaw":Launcher(g,true);break;
                case "chinalake":PumpGrenade(g);break;
                case "m32a1":RevolvingGrenade(g);break;
                case "r10":Crossbow(g,false);break;
                case "repeater":Crossbow(g,true);break;
                default:throw new ArgumentException(g.item.id);
            }
        }
        static void Glock18(WeaponGeometry g)
        {
            // Exterior-only G18 silhouette: closed slide, side selector, polymer frame.
            // The extended magazine is a separate animated part; no G18C ports or foregrip.
            g.Part("Receiver",99,23,()=>{
                g.Poly(.029f,12,12,195,12,195,29,119,31,107,44,72,42,47,30,12,27);
                g.Guard(78,32,43,29,.014f);
                g.Box(161,28,58,7,.027f);g.Box(164,32,7,3,.030f);
                for(int s=-1;s<=1;s+=2){g.Box(77,27,13,4,.002f,s*.0158f);g.Box(85,42,9,8,.002f,s*.016f);}
                g.Pin(63,26,.003f,.032f);g.Pin(74,36,.0025f,.032f);
            });
            g.Part("Grip",49,73,()=>{
                g.Poly(.031f,38,28,80,39,75,61,66,88,59,126,17,122,0,110,11,78,23,48);
                g.Dark(()=>g.Poly(.033f,30,47,68,50,57,111,22,108,13,101));
                for(int n=0;n<13;n++)for(int s=-1;s<=1;s+=2)
                    g.Box(43-n*.65f,58+n*3.7f,25,1.4f,.001f,s*.017f);
                for(int n=0;n<3;n++)g.Box(69-n*4.5f,65+n*18,10,5,.031f);
                g.Box(33,123,44,4,.033f);
            });
            g.Part("Bolt",94,-3,()=>{
                // Top and right cheek are split around the ejection window.
                g.Box(106,-2,196,26,.006f,-.012f);
                g.Box(54,-2,92,26,.006f,.012f);g.Box(166,-2,76,26,.006f,.012f);
                g.Box(114,8,28,6,.006f,.012f);
                g.Box(54,-14,92,5,.025f);g.Box(166,-14,76,5,.025f);
                g.Box(12,-2,8,26,.028f);
                for(int s=-1;s<=1;s+=2)for(int n=0;n<7;n++)g.Box(21+n*3.2f,-2,1.2f,19,.0015f,s*.0158f);
                g.Sight(25,-17,-22,.025f);g.Sight(190,-17,-22,.010f);
                g.Box(131,-2,15,5,.002f,.016f);
            });
            g.Part("Barrel",149,0,()=>{
                g.Box(114,-3,27,20,.021f);g.Rod(128,0,195,0,.008f);g.Muzzle(195,204,0,.009f);
            });
            using(g.mesh.Group("Selector",g.P(26,-2,-.018f)))
            {
                g.Box(26,-2,11,9,.004f,-.018f);g.Box(29,2,10,4,.005f,-.020f);
            }
            g.Part("Magazine",39,119,()=>g.Dark(()=>{
                g.Poly(.023f,42,64,63,67,40,200,14,196);
                g.Box(26,199,32,7,.032f);
                for(int s=-1;s<=1;s+=2)g.Beam(36,130,26,186,2,.0015f,s*.0125f);
            }));
        }
        static void Beretta(WeaponGeometry g)
        {
            float end=g.item.muzzle,front=end-18;
            g.Part("Receiver",70,25,()=>{
                g.Poly(.031f,4,12,front,12,front,30,108,35,94,51,46,49,30,30,4,27);
                g.Box(123,32,46,6,.028f);g.Guard(71,35,50,32,.012f);
                for(int s=-1;s<=1;s+=2){g.Box(52,26,24,4,.004f,s*.019f);g.Box(85,29,14,3,.004f,s*.020f);}
                g.Screw(43,25,.034f);g.Pin(68,31,.003f,.037f);
                g.Rail(135,front-3,34,.024f,10);
            });
            g.Part("Grip",54,54,()=>{
                g.Poly(.030f,36,35,80,38,69,116,20,111,22,94);
                g.Dark(()=>g.Poly(.035f,39,43,72,46,62,103,27,101));
                g.Screw(50,53,.037f);g.Screw(43,94,.037f);
                for(int n=0;n<11;n++)for(int s=-1;s<=1;s+=2)g.Box(49-n*.8f,59+n*3.7f,22,1.3f,.001f,s*.018f);
            });
            g.Part("Bolt",80,-6,()=>{
                // Beretta open-top slide: two cheeks around an exposed barrel.
                for(int s=-1;s<=1;s+=2){g.Box((front+8)/2,-1,front-8,23,.008f,s*.014f);
                    for(int n=0;n<9;n++)g.Box(18+n*3,-3,1.3f,16,.0015f,s*.0186f);}
                g.Box(28,-10,42,9,.032f);g.Box(front-11,-8,22,9,.031f);
                g.Sight(27,-15,-23,.027f);g.Sight(front-8,-15,-23,.019f);
                g.Pin(18,-1,.003f,.038f);
            });
            g.Part("Barrel",115,0,()=>{
                g.Rod(50,0,front,0,.0085f);g.Muzzle(front,end,0,.0095f);
                for(int n=0;n<5;n++)g.Rod(end-11+n*2,0,end-10+n*2,0,.0098f);
            });
            g.Part("Magazine",46,96,()=>{
                g.Dark(()=>{g.Poly(.023f,43,57,64,60,54,119,31,117);
                    g.Box(43,120,32,6,.033f);});
            });
            g.Part("Hammer",9,-6,()=>{g.Beam(12,2,2,-12,7,.012f);g.Box(5,-14,10,5,.016f);});
        }
        static void Revolver(WeaponGeometry g)
        {
            g.Part("Receiver",87,15,()=>{
                g.Poly(.024f,18,5,141,5,141,22,114,22,109,52,68,58,35,38,18,25);
                g.Box(98,-21,72,7,.027f);g.Guard(55,43,50,30,.012f);
                g.Box(58,-7,16,33,.024f);g.Box(126,-7,16,33,.024f);
                g.Screw(56,20,.028f);g.Screw(100,29,.027f);g.Pin(39,26,.004f,.030f);
                g.Box(41,5,15,5,.033f);
            });
            g.Part("Grip",39,61,()=>{
                g.Poly(.036f,35,32,70,49,58,127,22,134,2,121,7,100,17,78);
                g.Dark(()=>g.Poly(.039f,31,44,61,55,48,118,23,123,11,115,22,80));
                g.Screw(34,78,.042f);g.GripRibs(34,85,27,115,.040f,6);
            });
            g.Part("Cylinder",88,10,()=>{
                g.Rod(67,10,110,10,.018f);
                for(int n=0;n<6;n++){
                    float a=n*Mathf.PI/3,x=Mathf.Cos(a)*.012f,y=10+Mathf.Sin(a)*12;
                    g.Rod(70,y,106,y,.0075f,x);g.Dark(()=>g.Rod(106,y,107,y,.0035f,x));
                }
                g.Rod(66,10,70,10,.0215f);g.Rod(106,10,110,10,.0215f);
            });
            g.Part("Barrel",166,0,()=>{
                g.Rod(112,0,230,0,.013f);g.Muzzle(230,242,0,.013f);
                g.Box(181,16,120,18,.024f);g.Box(179,-15,124,6,.018f);
                g.Rod(117,22,225,22,.005f);g.Sight(231,-18,-29,.017f);
                for(int n=0;n<12;n++)g.Box(130+n*8,-19,3,1,.015f);
            });
            g.Part("Hammer",26,-4,()=>{g.Beam(31,8,24,-9,8,.012f);g.Box(20,-10,11,5,.017f);});
            g.Part("Sights",64,-23,()=>g.Sight(66,-24,-30,.027f));
        }
        static void Launcher(WeaponGeometry g,bool guided)
        {
            float end=g.item.muzzle,r=guided?.080f:.048f;
            g.Part("Receiver",end*.45f,0,()=>{
                g.Rod(14,0,end-30,0,r);g.Rod(18,0,32,0,r+.005f);g.Rod(end-70,0,end-48,0,r+.006f);
                if(!guided){g.Rod(22,0,548,0,.051f);g.Box(435,-57,310,18,.040f);g.Box(625,-49,160,8,.032f);}
                else{g.Box(420,-83,290,17,.052f);g.Box(590,74,290,17,.082f);
                    for(int n=0;n<4;n++){g.Box(320+n*115,-82,45,8,.075f);g.Pin(330+n*115,35,.007f,.167f);}}
                for(float x=90;x<end-80;x+=guided?150:110)g.Rod(x,0,x+5,0,r+.0018f);
                for(int s=-1;s<=1;s+=2){g.Box(240,0,110,22,.002f,s*(r+.002f));g.Box(end-170,12,80,12,.002f,s*(r+.002f));}
            });
            g.Part("Barrel",end-25,0,()=>g.Muzzle(end-40,end,0,r+.004f));
            g.Part("Stock",10,0,()=>{g.Muzzle(0,14,0,r+.004f);g.Box(100,64,125,25,guided?.10f:.07f);});
            g.Part("Grip",guided?475:430,110,()=>{
                float x=guided?475:430;
                g.Poly(.033f,x-22,65,x+24,65,x+12,158,x-24,158,x-32,143);
                g.Guard(x+14,65,53,43,.015f);g.GripRibs(x-4,93,x-8,146,.036f,9);
            });
            g.Part("Foregrip",guided?700:625,95,()=>{
                if(guided){g.Box(700,110,36,94,.038f);g.GripRibs(700,73,700,149,.041f,10);}
                else g.Box(625,55,110,22,.064f);
            });
            g.Part("Breech",26,0,()=>{g.Pin(35,0,.011f,(r+.009f)*2);g.Box(37,-r*1000-11,45,8,.035f);});
            g.Part("Sights",430,-r*1000,()=>{
                if(guided){
                    g.Box(408,-78,130,42,.050f,-.092f);g.Rod(360,-100,470,-100,.027f,-.114f);
                    g.Dark(()=>{g.Rod(351,-100,364,-100,.031f,-.114f);using(g.mesh.Transform(new Vector3(-.114f,0,0)))g.Muzzle(467,484,-100,.031f);});
                    g.Box(423,-124,76,13,.055f,-.114f);g.Box(410,-104,16,18,.008f,-.15f);
                }else{
                    g.Sight(348,-60,-132,.055f,true);g.Sight(655,-50,-123,.025f);
                    g.Beam(325,-60,345,-117,5,.012f);
                }
            });
        }
        static void PumpGrenade(WeaponGeometry g)
        {
            g.Part("Stock",145,35,()=>{
                g.Poly(.052f,0,13,33,8,261,43,285,65,249,89,107,103,0,128);
                g.Dark(()=>g.Box(9,71,18,115,.055f));g.Screw(182,65,.054f);
                for(int s=-1;s<=1;s+=2)g.ReliefPanel(140,70,95,22,.053f);
            });
            g.Part("Receiver",350,0,()=>{
                g.Poly(.063f,266,-32,475,-32,490,-14,490,41,375,47,355,72,307,68,297,47,266,40);
                g.Guard(309,49,76,40,.018f);g.Screw(291,-4,.065f);g.Screw(457,19,.065f);
                for(int s=-1;s<=1;s+=2)g.Box(397,-7,84,27,.002f,s*.033f);
            });
            g.Part("Barrel",650,0,()=>{
                g.Rod(470,0,843,0,.026f);g.Muzzle(843,875,0,.027f);
                g.Rod(477,58,783,58,.023f);g.Rod(780,58,795,58,.025f);
                g.Box(787,28,20,90,.018f);g.Sight(835,-29,-55,.030f);
            });
            g.Part("Pump",610,57,()=>{
                g.Poly(.062f,503,32,697,32,724,47,717,79,514,79,501,64);
                for(int n=0;n<14;n++){float x=515+n*13;g.Dark(()=>g.Box(x,62,3,36,.064f));}
                for(int s=-1;s<=1;s+=2)g.Box(492,48,40,7,.009f,s*.029f);
            });
            g.Part("Bolt",414,-5,()=>{g.Box(413,-5,89,27,.0635f);g.Box(438,6,19,9,.085f);});
            g.Part("Sights",332,-34,()=>g.Sight(335,-34,-49,.035f));
        }
        static void RevolvingGrenade(WeaponGeometry g)
        {
            g.Part("Stock",135,34,()=>{
                g.Box(119,4,215,25,.034f);g.Poly(.047f,0,13,38,0,185,0,196,23,102,71,49,112,0,116);
                g.Dark(()=>{g.Box(10,68,20,113,.052f);g.Box(118,33,58,25,.049f);});
                g.Screw(180,12,.052f);
            });
            g.Part("Receiver",331,25,()=>{
                g.Poly(.052f,210,-13,476,-13,476,10,291,20,284,68,222,64);
                g.Box(452,58,34,160,.044f);g.Rail(273,642,-29,.040f,15);
                g.Guard(252,64,67,41,.017f);g.Pin(465,92,.012f,.090f);
            });
            g.Part("Grip",226,80,()=>{
                g.Poly(.040f,224,55,266,60,248,167,202,163,199,140);g.GripRibs(233,84,223,151,.043f,10);
            });
            g.Part("Cylinder",371,65,()=>{
                g.Rod(302,65,440,65,.041f);
                for(int n=0;n<6;n++){
                    float a=n*Mathf.PI/3,x=Mathf.Sin(a)*.055f,y=65-Mathf.Cos(a)*55;
                    g.Rod(309,y,434,y,.027f,x);
                    g.Dark(()=>g.Rod(434,y,437,y,.0195f,x));
                }
                g.Rod(300,65,308,65,.079f);g.Rod(436,65,443,65,.079f);
                for(int s=-1;s<=1;s+=2)g.Box(370,64,86,12,.002f,s*.083f);
            });
            g.Part("Barrel",620,10,()=>{
                g.Rod(469,10,749,10,.030f);g.Muzzle(749,778,10,.032f);
                g.Rod(502,10,621,10,.040f);g.Rod(492,10,505,10,.043f);
                for(int n=0;n<7;n++)g.Rod(512+n*15,10,516+n*15,10,.042f);
            });
            g.Part("Foregrip",585,82,()=>{g.Box(585,81,34,94,.039f);g.GripRibs(585,45,585,119,.042f,9);});
            g.Part("Sights",489,-56,()=>{
                g.Box(490,-43,64,16,.045f);g.Rod(439,-69,554,-69,.019f);g.Rod(430,-69,447,-69,.024f);g.Muzzle(550,568,-69,.025f);
                g.Pin(488,-68,.009f,.063f);
            });
        }
        static void Crossbow(WeaponGeometry g,bool repeating)
        {
            float end=g.item.muzzle;
            g.Part("Stock",140,35,()=>{
                g.Box(10,49,20,145,.053f);
                g.Beam(22,-10,286,20,28,.038f);g.Beam(22,112,266,62,28,.038f);
                g.Beam(145,72,200,12,20,.035f);g.Box(121,-18,173,24,.046f);
                g.Dark(()=>g.Box(8,49,16,140,.055f));
            });
            g.Part("Receiver",410,14,()=>{
                g.Poly(.048f,245,-9,673,-9,end-4,2,end-4,30,301,37,265,64,245,49);
                for(int s=-1;s<=1;s+=2)g.Box(561,0,390,12,.009f,s*.026f);
                g.Guard(289,44,71,42,.016f);g.Rail(308,532,-23,.032f,14);
                g.Screw(317,14,.052f);g.Screw(605,14,.052f);
            });
            g.Part("Grip",267,71,()=>{
                g.Poly(.038f,255,45,299,53,278,149,232,143,229,119);g.GripRibs(267,76,255,135,.041f,9);
            });
            g.Part("Foregrip",522,49,()=>{
                g.Poly(.056f,429,30,609,30,597,82,456,82,431,58);
                g.Box(524,30,204,7,.099f);g.GripRibs(505,40,505,76,.059f,7);
            });
            g.Part("Barrel",686,0,()=>{g.Box((end+475)/2,-10,end-475,7,.023f);g.Box(end-7,7,14,38,.045f);});
            g.Part("Limbs",691,0,()=>{
                for(int s=-1;s<=1;s+=2){
                    Vector3 a=g.P(714,6,s*.025f),b=g.P(778,5,s*.110f),c=g.P(660,7,s*.185f);
                    for(int split=-1;split<=1;split+=2){Vector3 dy=Vector3.up*split*.012f;g.mesh.Beam(a+dy,b+dy,.015f,g.material,false,.032f);g.mesh.Beam(b+dy,c+dy,.014f,g.material,false,.030f);}
                    g.Box(719,4,44,32,.028f,s*.042f);
                }
            });
            for(int s=-1;s<=1;s+=2){int side=s;using(g.mesh.Group(s<0?"CamLeft":"CamRight",g.P(660,7,side*.185f))){
                Vector3 p=g.P(660,7,side*.185f);
                g.mesh.Cylinder(p-Vector3.up*.012f,.037f,.024f,g.material,12,-1,false);
                g.Dark(()=>g.mesh.Torus(p,.035f,.003f,g.material,default,360,24,false));
                g.mesh.Cylinder(p-Vector3.up*.018f,.006f,.036f,g.material,6,-1,false);
                for(int n=0;n<6;n++){float a=n*Mathf.PI/3;g.Dark(()=>g.mesh.Box(p+new Vector3(Mathf.Sin(a)*.019f,.013f,Mathf.Cos(a)*.019f),new Vector3(.009f,.0015f,.009f),g.material,false));}
            }}
            for(int s=-1;s<=1;s+=2){int side=s;using(g.mesh.Group(s<0?"StringLeft":"StringRight",g.P(660,-8,side*.185f)))
                g.Dark(()=>g.mesh.Beam(g.P(660,-8,side*.185f),g.P(419,-12),.002f,g.material,false));}
            g.Part("Cables",666,18,()=>g.Dark(()=>{
                g.mesh.Beam(g.P(666,18,-.185f),g.P(666,18,.185f),.002f,g.material,false);
            }));
            g.Part("Arrow",615,-17,()=>{
                g.Rod(423,-17,end-16,-17,.0024f);g.Rod(end-20,-17,end,-17,.004f);
                for(int s=-1;s<=1;s+=2)g.Box(460,-17,43,2,.011f,s*.006f);
                g.Box(460,-22,43,9,.002f);
            });
            g.Part("CockingLever",330,40,()=>{
                if(repeating){g.Beam(342,67,570,112,14,.020f);g.Beam(570,112,600,72,14,.020f);g.Box(555,111,79,20,.046f);}
                else{g.Pin(296,19,.008f,.079f);g.Box(299,38,11,38,.017f,-.044f);g.Pin(299,57,.007f,.105f);}
            });
            if(repeating)g.Part("Magazine",508,-74,()=>{
                g.Poly(.063f,412,-41,412,-102,604,-102,638,-69,622,-41);
                for(int s=-1;s<=1;s+=2)for(int n=0;n<5;n++)g.Box(518,-55-n*9,138,4,.0015f,s*.0325f);
                g.Box(506,-104,201,8,.072f);
            });
            g.Part("Sights",381,repeating?-141:-57,()=>{
                float y=repeating?-141:-57;
                g.Box(365,y+20,23,30,.030f);g.Box(489,y+20,23,30,.030f);
                g.Rod(319,y,523,y,.017f);g.Rod(311,y,334,y,.022f);g.Muzzle(519,541,y,.023f);
                g.Pin(421,y,.009f,.055f);
            });
        }
    }
}
