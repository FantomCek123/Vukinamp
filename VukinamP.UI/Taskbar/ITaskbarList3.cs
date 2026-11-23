using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace VukinamP.UI.Taskbar;

/// <summary>
/// Windows <c>ITaskbarList3</c> (sa metodama <c>ITaskbarList</c> i <c>ITaskbarList2</c> redom, kao u vtable-u).
/// Generisan COM radi i kad je ugrađen COM isključen trimovanjem.
/// </summary>
[GeneratedComInterface]
[Guid("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf")]
internal unsafe partial interface ITaskbarList3
{
    void HrInit();

    void AddTab(nint window);

    void DeleteTab(nint window);

    void ActivateTab(nint window);

    void SetActiveAlt(nint window);

    void MarkFullscreenWindow(nint window, int fullscreen);

    void SetProgressValue(nint window, ulong completed, ulong total);

    void SetProgressState(nint window, int flags);

    void RegisterTab(nint tab, nint mdi);

    void UnregisterTab(nint tab);

    void SetTabOrder(nint tab, nint insertBefore);

    void SetTabActive(nint tab, nint mdi, uint reserved);

    void ThumbBarAddButtons(nint window, uint count, ThumbButton* buttons);

    void ThumbBarUpdateButtons(nint window, uint count, ThumbButton* buttons);

    void ThumbBarSetImageList(nint window, nint imageList);

    void SetOverlayIcon(nint window, nint icon, nint description);

    void SetThumbnailTooltip(nint window, nint tip);

    void SetThumbnailClip(nint window, nint clip);
}
