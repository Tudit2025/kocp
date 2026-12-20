using UnityEngine;

namespace Kocp.Weapons.Editor
{
    public static class WeaponRecipes
    {
        public static void Build(WeaponGeometry g)
        {
            switch(g.item.id)
            {
                case "300ss": Rattler(g);break;case "bcar": Scar(g);break;case "bm4": Benelli(g);break;
                case "gali": Galil(g);break;case "hka": HK416(g);break;case "hks": MP5(g);break;
                case "hkt": MP7(g);break;case "m500": Mossberg(g);break;case "rambo": M60(g);break;
                case "sbar": Bullpup(g);break;case "sr25sr93j1": SR25(g);break;case "sscm": Cross(g);break;
            }
            AddNormalDetails(g);
        }
        static void AddNormalDetails(WeaponGeometry g)
        {
            float x=0,y=0,w=0,h=0,depth=0;
            switch(g.item.id)
            {
                case "300ss":x=282;y=109;w=30;h=16;depth=.041f;break;
                case "bcar":x=251;y=120;w=51;h=13;depth=.052f;break;
                case "bm4":x=225;y=113;w=45;h=8;depth=.038f;break;
                case "gali":x=215;y=106;w=55;h=12;depth=.037f;break;
                case "hka":x=260;y=121;w=24;h=17;depth=.044f;break;
                case "hks":x=273;y=96;w=36;h=12;depth=.036f;break;
                case "hkt":x=357;y=112;w=66;h=14;depth=.039f;break;
                case "m500":x=216;y=106;w=42;h=9;depth=.035f;break;
                case "rambo":x=161;y=120;w=55;h=18;depth=.065f;break;
                case "sbar":x=138;y=103;w=62;h=16;depth=.047f;break;
                case "sr25sr93j1":x=219;y=121;w=25;h=16;depth=.040f;break;
                case "sscm":x=193;y=116;w=33;h=17;depth=.037f;break;
            }
            g.Part("Receiver",x,y,()=>g.ReliefPanel(x,y,w,h,depth));
        }
        static void Rattler(WeaponGeometry g)
        {
            g.Part("Receiver",210,94,()=>{g.Poly(.041f,160,64,188,59,310,60,318,91,304,96,304,120,263,125,258,108,213,107,200,98,169,96);g.Rail(191,314,53,.026f);g.Screw(183,87,.041f);g.Screw(252,100,.041f);g.Screw(319,66,.041f);});
            g.Part("Stock",165,75,()=>{g.Box(42,101,27,67,.026f);g.Beam(55,71,157,70,5,.016f);g.Beam(55,78,159,78,4,.016f);for(int i=0;i<3;i++)g.Beam(67+i*27,71,61+i*27,77,3,.016f);g.Box(162,78,9,26,.035f);g.Pin(162,78,.005f,.040f);for(int i=0;i<5;i++)g.Box(40,112+i*3,14,1,.027f);});
            g.Part("Grip",197,113,()=>{g.Poly(.032f,186,98,211,110,206,126,196,174,175,168,184,135,190,114);g.GripRibs(195,130,185,160,.032f);});
            g.Part("Trigger",237,109,()=>g.Guard(215,109,44,22));
            g.Part("Magazine",281,124,()=>{g.Poly(.025f,264,124,304,121,309,164,319,197,276,207,267,169);g.Beam(274,135,280,181,2,.026f);g.Beam(294,134,300,179,2,.026f);g.Beam(277,202,316,193,4,.028f);});
            g.Part("Handguard",365,82,()=>g.SlottedHandguard(318,451,59,28,.044f,7));
            g.Part("Barrel",460,75,()=>{g.Rod(444,75,470,75,.010f);g.Muzzle(469,486,75,.011f);});
            g.Part("Bolt",237,76,()=>{g.Box(231,75,45,9,.042f);g.Dark(()=>g.Box(219,78,12,6,.012f,-.025f));g.Screw(249,75,.044f);});
        }
        static void Scar(WeaponGeometry g)
        {
            g.Part("Receiver",229,108,()=>{g.Poly(.052f,148,91,357,90,371,101,359,127,278,131,268,148,223,145,219,132,186,130,154,121);g.Rail(157,360,87,.030f);foreach(int x in new[]{170,204,282,323,349})g.Screw(x,110,.052f);});
            g.Part("Stock",151,112,()=>{g.Poly(.045f,26,102,89,100,99,106,149,103,149,123,100,128,84,147,36,168,26,164);g.Box(28,135,6,64,.049f);g.Poly(.048f,53,104,107,103,113,112,53,118);g.Box(145,113,10,31,.056f);g.Pin(145,115,.006f,.060f);});
            g.Part("Grip",175,137,()=>{g.Poly(.033f,157,129,185,130,196,147,185,178,157,174,165,145);g.GripRibs(177,148,174,171,.033f);});
            g.Part("Trigger",206,133,()=>g.Guard(187,132,35,21));
            g.Part("Magazine",246,145,()=>{g.Poly(.030f,225,144,263,144,263,186,229,191);for(int i=0;i<3;i++)g.Box(234+i*9,166,3,32,.031f);g.Box(246,188,37,4,.033f);});
            g.Part("Handguard",312,126,()=>{g.Box(315,127,83,8,.052f);for(int side=-1;side<=1;side+=2)for(int i=0;i<11;i++)g.Box(280+i*7,121,3,8,.006f,side*.029f);});
            g.Part("Barrel",408,110,()=>{g.Rod(358,110,463,110,.010f);g.Rod(365,119,410,119,.006f);g.Muzzle(462,486,110,.013f);g.Rod(374,110,383,110,.015f);});
            g.Part("Sights",165,88,()=>{g.Sight(164,88,70,.023f,true);g.Sight(368,108,68,.025f);});
            g.Part("Bolt",242,104,()=>{g.Box(242,103,62,5,.054f);g.Dark(()=>g.Rod(219,106,229,106,.004f,-.038f));g.Pin(225,106,.004f,.072f);});
        }
        static void Benelli(WeaponGeometry g)
        {
            g.Part("Receiver",223,106,()=>{g.Poly(.038f,179,96,270,94,280,101,274,117,204,122,179,115);g.Rail(189,244,92,.022f,6);g.Screw(204,109,.039f);g.Screw(255,107,.039f);});
            g.Part("Stock",180,107,()=>{g.Poly(.034f,29,115,44,114,76,136,73,163,31,168);g.Rod(69,134,178,106,.012f);g.Box(30,143,5,48,.037f);g.Pin(87,130,.005f,.036f);});
            g.Part("Grip",165,128,()=>{g.Poly(.031f,161,119,178,124,173,145,162,171,142,166,150,141);g.GripRibs(163,140,153,164,.031f);});
            g.Part("Trigger",196,120,()=>g.Guard(178,119,36,19));
            g.Part("Handguard",324,109,()=>{g.Poly(.039f,279,102,372,101,377,110,368,120,283,120);for(int i=0;i<11;i++)g.Box(286+i*7,112,2,13,.040f);});
            g.Part("Barrel",432,99,()=>{g.Rod(271,99,477,99,.0105f);g.Muzzle(475,483,99,.0108f);g.Rod(277,113,471,113,.012f);g.Rod(452,113,460,113,.016f);});
            g.Part("Sights",198,94,()=>{g.Sight(196,95,84,.022f,true);g.Sight(466,96,86,.015f);});
            g.Part("Bolt",247,103,()=>{g.Box(249,104,30,7,.040f);g.Pin(253,108,.004f,.062f);});
        }
        static void Galil(WeaponGeometry g)
        {
            // User reference ab8c6e73: classic ARM, extended stock, folded bipod and carry handle.
            g.Part("Receiver",206,103,()=>{g.Poly(.037f,151,97,160,91,166,86,268,85,277,91,275,114,253,117,219,115,213,123,184,123,178,119,153,117);g.Box(216,87,103,4,.039f);foreach(int x in new[]{166,193,241,261})g.Screw(x,105,.038f);g.Beam(181,107,207,112,2,.039f);});
            g.Part("Stock",151,104,()=>{g.Poly(.025f,27,103,33,103,36,150,32,155,27,153);g.Rod(34,105,143,101,.005f);g.Rod(34,147,92,111,.005f);g.Rod(92,111,143,109,.005f);g.Box(145,108,9,18,.033f);g.Pin(149,107,.006f,.038f);g.Box(117,107,4,7,.019f);});
            g.Part("Grip",169,125,()=>{g.Poly(.030f,160,120,178,120,178,132,163,167,143,172,148,161);g.GripRibs(168,137,156,163,.030f);});
            g.Part("Trigger",203,122,()=>g.Guard(179,119,38,15));
            g.Part("Magazine",239,115,()=>{
                g.Poly(.027f,220,114,247,115,250,138,255,161,263,184,268,192,244,201,236,188,229,166,224,141);
                for(int side=-1;side<=1;side+=2)for(int rib=0;rib<3;rib++){
                    float x=226+rib*8,offset=side*.014f;
                    g.Beam(x,119,x+4,142,1.7f,.0015f,offset);g.Beam(x+4,142,x+9,165,1.7f,.0015f,offset);g.Beam(x+9,165,x+17,188,1.7f,.0015f,offset);
                }
                g.Beam(244,199,267,191,3,.030f);
            });
            g.Part("Handguard",311,102,()=>{
                g.Poly(.048f,278,90,344,90,346,94,346,116,341,119,279,118,276,114,276,94);
                // Long horizontal reliefs follow the reference's wooden panels on both sides.
                for(int side=-1;side<=1;side+=2)for(int row=0;row<4;row++)g.Rod(287,96+row*5,335,96+row*5,.0015f,side*.024f,12);
                foreach(int x in new[]{282,340})foreach(int y in new[]{95,103})g.Screw(x,y,.048f);
            });
            g.Part("HandguardBands",276,102,()=>{g.Box(275,103,4,31,.051f);g.Box(347,103,4,29,.051f);});
            g.Part("Barrel",414,99,()=>{g.Rod(346,99,465,99,.006f);g.Muzzle(461,482,99,.010f);g.Rod(269,87,388,87,.007f);g.Box(389,96,9,21,.025f);g.Rod(382,99,395,99,.010f);});
            g.Part("Sights",266,86,()=>{g.Sight(166,86,72,.023f,true);g.Sight(389,87,68,.022f);g.Box(392,73,6,5,.018f);});
            g.Part("Bolt",234,92,()=>{g.Box(237,94,39,6,.039f);g.Pin(265,91,.004f,.058f);g.Dark(()=>g.Rod(265,91,265,80,.004f,.025f));});
            g.Part("Bipod",389,108,()=>{
                g.Pin(389,108,.006f,.061f);
                for(int side=-1;side<=1;side+=2){float depth=side*.029f;
                    g.Rod(388,111,350,116,.003f,depth);g.Rod(350,116,278,119,.003f,depth);
                    g.Beam(278,118,270,122,4,.008f,depth);g.Box(270,121,5,9,.012f,depth);
                    g.Box(386,113,9,5,.009f,depth);g.Box(388,116,4,9,.008f,depth);
                }
            });
            g.Part("CarryHandle",275,93,()=>{
                // Folded handle follows the underside outline of the supplied catalog photo.
                g.Pin(275,94,.0045f,.059f);g.Rod(275,96,272,121,.003f,-.032f);
                g.Rod(272,121,284,123,.003f,-.032f);g.Rod(284,123,300,123,.003f,-.032f);
                g.Dark(()=>g.Rod(285,123,303,123,.005f,-.032f));
            });
        }
        static void HK416(WeaponGeometry g)
        {
            g.Part("Receiver",222,103,()=>{g.Poly(.044f,168,81,283,80,289,112,279,135,241,138,235,121,209,120,201,114,170,112);g.Rail(174,289,76,.028f);foreach(int x in new[]{183,212,257,275})g.Screw(x,103,.045f);});
            g.Part("Stock",167,92,()=>{g.Rod(75,91,172,91,.013f);g.Poly(.043f,31,85,143,83,152,89,145,107,99,113,37,113);g.Box(31,116,6,75,.046f);g.Beam(48,146,97,114,6,.030f);g.Beam(49,117,49,145,5,.030f);g.Beam(32,151,48,151,5,.030f);g.Pin(119,100,.006f,.046f);});
            g.Part("Grip",185,131,()=>{g.Poly(.032f,174,121,195,129,197,143,185,182,158,183,164,156,178,135);g.GripRibs(185,148,174,176,.032f);});
            g.Part("Trigger",221,121,()=>g.Guard(201,121,40,23));
            g.Part("Magazine",260,136,()=>{g.Poly(.025f,244,136,277,133,280,167,294,199,260,211,249,173);for(int i=0;i<3;i++)g.Beam(251+i*9,144,256+i*9,177,2,.026f);g.Beam(262,205,291,195,3,.028f);});
            g.Part("Handguard",354,93,()=>{g.SlottedHandguard(289,437,80,27,.049f,8);for(int side=-1;side<=1;side+=2)for(int i=0;i<19;i++)g.Box(294+i*7.5f,94,3.3f,14,.005f,side*.026f);});
            g.Part("Barrel",463,91,()=>{g.Rod(434,91,469,91,.0105f);g.Muzzle(465,485,91,.012f);});
            g.Part("Sights",211,75,()=>{g.Sight(209,74,49,.022f,true);g.Sight(421,76,46,.024f);});
            g.Part("Bolt",233,91,()=>{g.Box(229,91,47,9,.046f);g.Pin(177,83,.004f,.067f);});
        }
        static void MP5(WeaponGeometry g)
        {
            g.Part("Receiver",252,81,()=>{g.Poly(.034f,168,65,201,57,345,58,352,78,339,101,300,110,269,112,249,104,198,105,186,92,169,91);g.Rod(185,65,345,65,.011f);g.Box(275,99,66,14,.036f);foreach(int x in new[]{196,263,300,329})g.Screw(x,85,.036f);});
            g.Part("Stock",177,79,()=>{g.Box(35,105,8,69,.027f);for(int side=-1;side<=1;side+=2)g.Rod(40,77,187,77,.0037f,side*.020f);g.Box(178,80,16,29,.046f);g.Pin(181,80,.005f,.048f);});
            g.Part("Grip",221,118,()=>{g.Poly(.031f,205,106,245,107,248,127,232,180,202,178,211,146);g.GripRibs(232,133,218,173,.031f);});
            g.Part("Trigger",278,111,()=>g.Guard(247,109,49,24));
            g.Part("Magazine",313,110,()=>{g.Poly(.023f,302,108,326,105,332,147,344,181,358,202,340,214,321,183,309,150);g.Beam(311,122,319,158,2,.024f);g.Beam(320,159,335,195,2,.024f);g.Beam(341,207,355,198,3,.026f);});
            g.Part("Handguard",395,79,()=>{g.Poly(.043f,350,65,432,62,443,72,438,90,352,95);for(int i=0;i<13;i++)g.Box(356+i*6,82,2,16,.044f);});
            g.Part("Barrel",460,80,()=>{g.Rod(437,80,474,80,.010f);g.Muzzle(470,480,80,.011f);g.Rod(339,57,442,57,.006f);g.Rod(450,80,457,80,.015f);});
            g.Part("Sights",222,59,()=>{g.Sight(220,59,43,.021f,true);g.Sight(446,66,38,.022f,true);});
            g.Part("Bolt",340,58,()=>{g.Box(335,59,18,7,.035f);g.Pin(343,58,.004f,.053f);});
        }
        static void MP7(WeaponGeometry g)
        {
            g.Part("Receiver",329,112,()=>{g.Poly(.039f,212,89,235,84,431,85,447,97,447,131,413,139,313,140,305,130,279,131,271,139,250,135,237,119,214,116);g.Rail(237,432,82,.026f);foreach(int x in new[]{245,283,335,402,431})g.Screw(x,114,.040f);});
            g.Part("Stock",216,110,()=>{g.Box(35,125,9,49,.027f);for(int side=-1;side<=1;side+=2)g.Rod(40,106,218,106,.0035f,side*.022f);g.Box(212,107,8,30,.050f);});
            g.Part("Grip",288,141,()=>{g.Poly(.033f,275,132,306,133,307,182,301,205,279,205,275,180);g.GripRibs(289,147,290,194,.033f,10);});
            g.Part("Magazine",290,201,()=>{g.Box(290,207,29,7,.035f);g.Box(291,186,24,34,.022f);});
            g.Part("Trigger",337,139,()=>g.Guard(309,138,53,22));
            g.Part("Foregrip",421,138,()=>{g.Poly(.028f,411,136,432,136,431,196,424,203,413,200);g.GripRibs(422,148,422,194,.028f,10);g.Pin(422,138,.004f,.033f);});
            g.Part("Handguard",385,122,()=>{for(int side=-1;side<=1;side+=2)for(int i=0;i<12;i++)g.Box(363+i*6,116,3,12,.005f,side*.022f);});
            g.Part("Barrel",466,112,()=>{g.Rod(443,112,471,112,.0085f);g.Muzzle(467,483,112,.010f);});
            g.Part("Sights",250,83,()=>{g.Sight(249,82,64,.020f);g.Sight(420,82,61,.020f);});
            g.Part("Optic",330,77,()=>{g.Box(330,80,39,7,.026f);g.Rod(310,66,351,66,.014f);g.Dark(()=>g.Muzzle(342,352,66,.014f));g.Pin(326,66,.005f,.035f);});
            g.Part("Bolt",224,95,()=>{g.Box(225,93,13,8,.041f);g.Pin(227,93,.004f,.052f);});
        }
        static void Mossberg(WeaponGeometry g)
        {
            g.Part("Receiver",212,102,()=>{g.Poly(.035f,174,94,238,93,249,97,249,112,204,116,180,112);g.Box(209,94,56,3,.037f);g.Screw(185,104,.036f);g.Screw(235,104,.036f);});
            g.Part("Stock",174,110,()=>{g.Poly(.037f,30,110,64,108,122,120,158,105,175,106,179,114,158,129,134,131,80,151,37,165,30,162);g.Box(31,138,5,51,.041f);g.Pin(145,119,.003f,.040f);});
            g.Part("Trigger",197,116,()=>g.Guard(181,114,28,14));
            g.Part("Pump",345,113,()=>{g.Poly(.043f,299,106,396,104,403,110,398,122,302,122,296,117);for(int i=0;i<17;i++)g.Box(303+i*5.5f,114,2.1f,14,.045f);});
            g.Part("Barrel",439,105,()=>{g.Rod(245,105,479,105,.011f);g.Muzzle(475,482,105,.0115f);g.Rod(245,117,472,117,.012f);g.Rod(462,117,477,117,.014f);});
            g.Part("Heatshield",339,96,()=>{g.Box(336,94,174,2,.024f);for(int side=-1;side<=1;side+=2)for(int i=0;i<18;i++)g.Box(251+i*10,98,4,7,.003f,side*.012f);});
            g.Part("Bolt",218,103,()=>{g.Box(222,101,28,6,.036f);g.Pin(198,101,.0035f,.038f);});
            g.Part("Sights",474,98,()=>g.Dark(()=>g.Pin(474,97,.0017f,.004f)));
        }
        static void M60(WeaponGeometry g)
        {
            g.Part("Receiver",184,119,()=>{g.Poly(.065f,111,99,243,98,252,114,246,136,204,140,180,136,124,132,111,119);foreach(int x in new[]{126,153,184,217,239})g.Screw(x,121,.066f);g.Box(229,124,37,18,.069f);});
            g.Part("Stock",113,111,()=>{g.Poly(.046f,70,101,96,99,112,104,115,125,98,151,75,156,70,151);g.Box(71,128,4,51,.049f);g.Pin(102,116,.005f,.049f);});
            g.Part("Grip",194,140,()=>{g.Poly(.036f,182,135,209,137,210,149,201,172,184,170,189,148);g.GripRibs(199,148,193,167,.036f);});
            g.Part("Trigger",224,139,()=>g.Guard(210,137,30,19));
            g.Part("Handguard",297,129,()=>{g.Poly(.059f,252,119,343,118,350,127,343,139,254,140);for(int i=0;i<15;i++)g.Box(255+i*6,129,2,17,.060f);});
            g.Part("Barrel",417,114,()=>{g.Rod(246,114,464,114,.013f);g.Muzzle(461,485,114,.016f);g.Rod(343,128,450,128,.011f);g.Beam(446,127,450,115,6,.027f);g.Rod(371,114,379,114,.018f);});
            g.Part("Sights",154,99,()=>{g.Sight(154,99,86,.029f,true);g.Beam(399,110,420,86,3,.011f);g.Beam(420,86,449,110,3,.011f);g.Box(421,92,2,12,.003f);});
            g.Part("FeedCover",241,102,()=>{g.Poly(.073f,124,97,225,96,243,103,242,110,123,110);g.Pin(241,102,.006f,.078f);g.Box(185,97,83,4,.057f);for(int x=141;x<220;x+=15)g.Screw(x,102,.074f);});
            g.Part("Bolt",226,119,()=>{g.Box(226,116,28,8,.070f);g.Pin(225,120,.005f,.096f);});
            g.Part("Bipod",443,128,()=>{for(int side=-1;side<=1;side+=2){g.Rod(351,142,443,128,.0045f,side*.024f);g.Box(351,142,8,4,.012f,side*.025f);}g.Pin(443,128,.007f,.057f);});
        }
        static void Bullpup(WeaponGeometry g)
        {
            g.Part("Receiver",145,90,()=>{g.Poly(.047f,78,61,188,58,201,65,200,101,181,117,113,125,80,109);g.Box(137,58,99,5,.046f);g.Rail(199,345,60,.029f);foreach(int x in new[]{91,143,178})g.Screw(x,92,.049f);});
            g.Part("Stock",82,99,()=>{g.Box(35,107,11,73,.040f);g.Beam(40,94,99,121,7,.040f);g.Beam(99,121,99,136,6,.040f);g.Beam(99,136,72,160,7,.040f);g.Beam(72,160,44,160,7,.040f);g.Beam(44,160,37,149,7,.040f);g.Beam(37,149,37,93,7,.040f);g.Beam(82,115,120,125,10,.041f);g.Pin(76,92,.006f,.048f);});
            g.Part("Grip",238,127,()=>{g.Poly(.033f,234,114,253,120,252,137,242,178,221,174,230,145);g.GripRibs(242,137,231,169,.033f);});
            g.Part("Trigger",278,117,()=>g.Guard(254,116,49,22));
            g.Part("Magazine",170,123,()=>{g.Poly(.028f,147,128,184,121,201,187,164,199);for(int i=0;i<3;i++)g.Beam(157+i*9,135,168+i*9,184,2,.029f);g.Beam(164,195,199,184,4,.032f);});
            g.Part("Handguard",310,101,()=>{g.SlottedHandguard(201,428,71,34,.051f,9);g.Poly(.052f,184,101,225,99,241,108,296,105,310,109,304,119,247,120,235,112,207,114,197,128,181,128);});
            g.Part("Barrel",459,78,()=>{g.Rod(425,78,467,78,.009f);g.Muzzle(462,485,78,.011f);});
            g.Part("Bolt",143,86,()=>{g.Box(146,86,50,9,.049f);g.Pin(143,91,.004f,.067f);});
        }
        static void SR25(WeaponGeometry g)
        {
            g.Part("Receiver",198,112,()=>{g.Poly(.040f,145,96,159,91,234,92,242,101,235,132,205,135,199,121,180,121,171,113,146,112);g.Rail(158,237,91,.026f,6);foreach(int x in new[]{155,177,208,228})g.Screw(x,109,.041f);});
            g.Part("Stock",146,104,()=>{g.Poly(.043f,27,97,124,96,146,99,146,111,128,117,37,149,27,145);g.Box(28,123,4,49,.046f);g.Pin(132,107,.004f,.045f);});
            g.Part("Grip",161,131,()=>{g.Poly(.029f,157,124,172,128,167,138,161,145,158,164,139,161,146,145);g.GripRibs(156,143,149,158,.029f);});
            g.Part("Trigger",190,122,()=>g.Guard(176,122,29,19));
            g.Part("Magazine",219,133,()=>g.Dark(()=>{g.Box(219,145,27,28,.027f);g.Box(219,158,28,3,.030f);for(int i=0;i<3;i++)g.Box(211+i*8,146,2,18,.029f);}));
            g.Part("Handguard",303,105,()=>{g.Rod(241,105,368,105,.025f);g.Rod(241,105,249,105,.027f);g.Rod(360,105,368,105,.027f);for(int i=0;i<10;i++)g.Screw(252+i*11,104,.049f);});
            g.Part("Barrel",422,101,()=>{g.Rod(366,101,478,101,.011f);g.Muzzle(476,485,101,.0115f);g.Rod(369,101,377,101,.014f);});
            g.Part("Bolt",199,104,()=>{g.Box(201,102,43,6,.041f);g.Pin(150,96,.003f,.057f);});
        }
        static void Cross(WeaponGeometry g)
        {
            g.Part("Receiver",176,112,()=>{g.Poly(.037f,129,104,145,98,211,97,219,105,214,127,177,129,170,120,152,122,140,115,129,114);g.Rail(152,213,95,.025f,6);foreach(int x in new[]{143,169,204})g.Screw(x,113,.039f);});
            g.Part("Stock",127,112,()=>{g.Box(31,129,7,47,.031f);g.Beam(43,112,124,112,5,.021f);g.Beam(78,116,68,151,5,.020f);g.Beam(68,151,43,151,5,.020f);g.Beam(43,151,43,111,5,.020f);g.Beam(47,133,74,133,5,.024f);g.Box(69,105,49,7,.026f);g.Box(50,135,16,12,.027f);g.Pin(124,112,.005f,.042f);});
            g.Part("Grip",139,131,()=>{g.Poly(.030f,133,122,146,126,147,141,143,163,127,162,129,142);g.GripRibs(139,136,136,157,.030f);});
            g.Part("Trigger",162,127,()=>g.Guard(148,126,27,12));
            g.Part("Magazine",196,128,()=>{g.Poly(.029f,178,130,214,128,214,141,178,145);g.Box(196,141,37,3,.032f);});
            g.Part("Handguard",308,105,()=>g.SlottedHandguard(218,407,97,15,.042f,11));
            g.Part("Barrel",448,106,()=>{g.Rod(404,106,479,106,.0105f);g.Muzzle(476,486,106,.011f);});
            g.Part("Bolt",157,108,()=>{g.Rod(151,106,201,106,.010f);g.Pin(156,110,.004f,.066f);g.Dark(()=>{g.Beam(156,111,160,122,3,.007f,.036f);g.Pin(161,123,.006f,.078f);});});
        }
    }
}
