using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    public sealed partial class AnimBrowserWindow
    {
        private TagReviewView? _review;

        partial void DrawReview(Rect r, ref bool drawn)
        {
            _review ??= new TagReviewView(this);
            _review.Draw(r);
            drawn = MiddleView == Middle.Review;
        }

        internal void ToggleReview()
        {
            if (MiddleView == Middle.Review)
            {
                MiddleView = Middle.Gallery;
                C.ClearSuggestions();
                return;
            }
            if (C.Loading) return;
            _review ??= new TagReviewView(this);
            _review.Start();
            MiddleView = Middle.Review;
        }
    }
}
