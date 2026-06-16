using CommunityToolkit.Mvvm.ComponentModel;

using JunEcho.Model.Entities.Navigation.Impl;
using JunEcho.Services;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace JunEcho.ViewModel.Pages
{
    internal partial class ScriptPageVM:ObservableObject
    {
        private readonly ScriptService _scriptService = new();
        [ObservableProperty]
        private Collection<NavigationItem> titles  = [];
        public ScriptPageVM()
        {
            foreach (var item in _scriptService.GetTitles())
            {
                titles.Add(item);
            }
        }
    }
}
