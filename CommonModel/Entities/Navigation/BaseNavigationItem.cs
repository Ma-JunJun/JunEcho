using CommonModel.Common.Enums;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace CommonModel.Entities.Navigation
{
    /// <summary>
    /// Base class for navigation menu items.
    /// Implements INotifyPropertyChanged so IsVisible changes propagate to UI bindings.
    /// </summary>
    public abstract class BaseNavigationItem : INotifyPropertyChanged
    {
        public NavigationItemTypes? NavType { get; set; }
        private string? _displayName;

        public string? DisplayName
        {
            get => _displayName;
            set { if (_displayName != value) { _displayName = value; OnPropertyChanged(); } }
        }
        public string? TagName { get; set; }
        public NavigationIcon Icon { get; set; }
        private bool _isVisible = true;
        public bool IsVisible
        {
            get => _isVisible;
            set
            {
                if (_isVisible == value) return;
                _isVisible = value;
                OnPropertyChanged();
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}

