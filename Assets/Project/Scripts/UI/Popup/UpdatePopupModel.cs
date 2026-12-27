using System;
using DMZ.Events;

namespace Popup
{
    public class UpdatePopupModel : IDisposable
    {
        public DMZState<string> LabelText = new();
        public bool HasStoreUrl;
        public Action OnUpdateClicked;

        public void Dispose()
        {
            LabelText?.Dispose();

            LabelText = null;
            OnUpdateClicked = null;
        }
    }
}
