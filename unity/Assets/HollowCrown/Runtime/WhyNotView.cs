using HollowCrown.Client;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// Why the key just pressed did nothing (M10, <see cref="WhyNot"/>): a few words over the player's panel, where the
    /// eye goes from the button that shook. Its place is kept while it is empty, so nothing moves when it comes.
    /// </summary>
    public sealed class WhyNotView
    {
        public WhyNotView(VisualElement foot)
        {
            OwnHudView.Box(Label, OwnHudView.Back, OwnHudView.Trim);
            Label.pickingMode = PickingMode.Ignore;
            Label.style.color = PageParts.Glow;
            Label.style.fontSize = 19;
            Label.style.marginBottom = 18; // clear of the + over the buttons
            Label.style.paddingLeft = Label.style.paddingRight = 14;
            Label.style.paddingTop = Label.style.paddingBottom = 3;
            Label.style.visibility = Visibility.Hidden;
            foot.Add(Label);
        }

        public Label Label { get; } = new Label(" ");
        public bool Shown { get; private set; }

        public void Apply(WhyNot why)
        {
            bool shown = why.Text.Length > 0;
            if (shown && !ReferenceEquals(Label.text, why.Text)) Label.text = why.Text;
            if (shown == Shown) return;
            Shown = shown;
            Label.style.visibility = shown ? Visibility.Visible : Visibility.Hidden;
        }
    }
}
