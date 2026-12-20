// MVVM command. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Windows.Input;

namespace WaggleHub.Infrastructure {
    public sealed class RelayCommand : ICommand {
        readonly Action<object> _run;
        readonly Func<object, bool> _can;
        public RelayCommand(Action<object> run, Func<object, bool> can = null) { _run = run; _can = can; }
        public RelayCommand(Action run, Func<bool> can = null) : this(o => run(), can == null ? (Func<object, bool>)null : o => can()) { }

        public event EventHandler CanExecuteChanged {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }
        public bool CanExecute(object p) { return _can == null || _can(p); }
        public void Execute(object p) { _run(p); }
    }
}
