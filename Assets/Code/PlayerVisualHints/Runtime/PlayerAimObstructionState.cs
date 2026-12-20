using UnityEngine;

namespace Kocp.PlayerVisualHints
{
    // Screen-space segment, already clipped to the camera viewport. No gameplay references.
    public readonly struct PlayerAimObstructionState
    {
        public readonly Vector2 ScreenStart, ScreenEnd;
        public readonly Rect Viewport;
        public PlayerAimObstructionState(Vector2 start, Vector2 end, Rect viewport)
        { ScreenStart=start;ScreenEnd=end;Viewport=viewport; }
        public bool IsValid=>Finite(ScreenStart)&&Finite(ScreenEnd)&&Finite(Viewport.position)&&Finite(Viewport.size)&&
            Viewport.width>0&&Viewport.height>0&&(ScreenEnd-ScreenStart).sqrMagnitude>.01f;

        public static bool TryProject(Camera camera, Vector3 obstruction, Vector3 aimPoint, out PlayerAimObstructionState state)
        {
            state=default;
            if(!camera||!Finite(obstruction)||!Finite(aimPoint))return false;
            Vector3 start=camera.WorldToScreenPoint(obstruction),end=camera.WorldToScreenPoint(aimPoint);
            float near=camera.nearClipPlane+.001f;
            if(start.z<near&&end.z<near)return false;
            if(start.z<near)
                start=camera.WorldToScreenPoint(Vector3.Lerp(obstruction,aimPoint,(near-start.z)/(end.z-start.z)));
            else if(end.z<near)
                end=camera.WorldToScreenPoint(Vector3.Lerp(aimPoint,obstruction,(near-end.z)/(start.z-end.z)));
            Rect viewport=camera.pixelRect;
            if(!Finite(start)||!Finite(end)||viewport.width<=0||viewport.height<=0)return false;
            Vector2 a=start,delta=(Vector2)end-a;
            float enter=0,exit=1;
            if(!ClipAxis(a.x,delta.x,viewport.xMin,viewport.xMax,ref enter,ref exit)||
                !ClipAxis(a.y,delta.y,viewport.yMin,viewport.yMax,ref enter,ref exit))return false;
            state=new PlayerAimObstructionState(a+delta*enter,a+delta*exit,viewport);
            return state.IsValid;
        }
        static bool ClipAxis(float origin,float delta,float min,float max,ref float enter,ref float exit)
        {
            if(Mathf.Abs(delta)<.000001f)return origin>=min&&origin<=max;
            float a=(min-origin)/delta,b=(max-origin)/delta;
            enter=Mathf.Max(enter,Mathf.Min(a,b));exit=Mathf.Min(exit,Mathf.Max(a,b));
            return enter<=exit;
        }
        static bool Finite(Vector2 value)=>float.IsFinite(value.x)&&float.IsFinite(value.y);
        static bool Finite(Vector3 value)=>Finite((Vector2)value)&&float.IsFinite(value.z);
    }
}
