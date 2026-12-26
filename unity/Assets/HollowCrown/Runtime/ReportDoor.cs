using System;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// Opens the page about a match (<see cref="ReportView"/>) once the match is over and there is something to say
    /// (<see cref="ReportHud.Shown"/>), on a panel and with a pointer of its own, and says which way the player goes from there.
    /// It stays until its owner goes.
    /// </summary>
    public sealed class ReportDoor : IDisposable
    {
        private readonly Transform _parent;
        private readonly string _leave;
        private readonly bool _watches;
        private UIDocument? _document;
        private ControlsDriver? _driver;

        /// <param name="leave">What the button out of the match says.</param>
        /// <param name="watches">There is somebody to show a match that is on the shelf (<see cref="HomeRunner"/>).</param>
        public ReportDoor(Transform parent, string leave, bool watches)
        {
            _parent = parent;
            _leave = leave ?? throw new ArgumentNullException(nameof(leave));
            _watches = watches;
        }

        public ReportView? View { get; private set; }
        public bool IsOpen => View != null;
        /// <summary>What was clicked in this frame.</summary>
        public ReportWay Way { get; private set; }

        /// <summary>A frame of it; whether it is up.</summary>
        /// <param name="kept">The match has been put on the shelf.</param>
        /// <param name="unkept">It could not be, and the player is told.</param>
        public bool Frame(ReportHud report, bool kept, bool unkept, float screenWidth, float screenHeight)
        {
            if (report == null) throw new ArgumentNullException(nameof(report));
            Way = ReportWay.Stay;
            if (View == null)
            {
                if (!report.Shown) return false;
                Open(report);
            }
            if (kept && _watches) View!.Offer();
            if (unkept) View!.Regret.style.display = DisplayStyle.Flex;
            Vector2? at = PageParts.Place(View!.Screen, _driver!.Pointer, screenWidth, screenHeight);
            View.Point(at);
            if (at != null && _driver.ConfirmPressed) Way = View.Click(at.Value);
            return true;
        }

        private void Open(ReportHud report)
        {
            UnityEngine.InputSystem.InputActionMap map = ControlBindings.CreateDefault();
            map.Enable();
            _driver = new ControlsDriver(map);
            _document = OwnHudView.CreateDocument(_parent);
            _document.sortingOrder = 1; // over the match's panel
            View = new ReportView(_document.rootVisualElement, report, _leave);
        }

        public void Dispose()
        {
            if (_document != null)
            {
                _document.gameObject.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(_document.gameObject);
                else UnityEngine.Object.DestroyImmediate(_document.gameObject);
            }
            _driver?.Map.Disable();
            _driver?.Map.Dispose();
            (_document, _driver, View) = (null, null, null);
        }
    }
}
