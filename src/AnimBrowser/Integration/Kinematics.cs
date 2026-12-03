using System;
using Studio;

namespace HS2SandboxPlugin.AnimBrowserNext.Integration
{
    /// <summary>FK / IK switches of a character (spec §7.3), set the way Studio's own kinematics panel sets them.</summary>
    internal static class Kinematics
    {
        public static (bool fk, bool ik) Get(OCIChar? oci)
        {
            try
            {
                var info = oci?.oiCharInfo;
                return info == null ? (false, false) : (info.enableFK, info.enableIK);
            }
            catch (Exception)
            {
                return (false, false);
            }
        }

        public static void Set(OCIChar? oci, bool fk, bool ik)
        {
            if (oci?.oiCharInfo == null) return;
            try
            {
                if (oci.oiCharInfo.enableFK != fk) oci.ActiveKinematicMode(OICharInfo.KinematicMode.FK, fk, true);
                if (oci.oiCharInfo.enableIK != ik) oci.ActiveKinematicMode(OICharInfo.KinematicMode.IK, ik, true);
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("AnimBrowser: FK/IK switch failed: " + ex.Message);
            }
        }
    }
}
