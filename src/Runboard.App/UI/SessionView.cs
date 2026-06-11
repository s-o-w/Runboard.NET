using Runboard.Core.Interfaces;
using Runboard.Core.Models;
using Terminal.Gui;

namespace Runboard.App.UI
{
    public class SessionView : View
    {
        private readonly Session _session;
        private readonly IProcessHandle _processHandle;
        private readonly TerminalView _terminalView;

        public SessionView(Session session, IProcessHandle processHandle)
        {
            _session = session;
            _processHandle = processHandle;

            Title = $"Session: {session.Name}";
            BorderStyle = LineStyle.Single;
            CanFocus = true;

            _terminalView = new TerminalView(_processHandle)
            {
                X = 0,
                Y = 0,
                Width = Dim.Fill(),
                Height = Dim.Fill()
            };
            Add(_terminalView);
        }

        /// <summary>
        /// Focus the embedded terminal directly. Key events in Terminal.Gui v2 route to
        /// the focused view, so the terminal — not this container — must hold focus for
        /// keystrokes to reach the PTY.
        /// </summary>
        public void FocusTerminal() => _terminalView.SetFocus();
    }
}
