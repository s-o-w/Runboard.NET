using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Runboard.Core.Interfaces;
using Terminal.Gui;

namespace Runboard.App.UI
{
    /// <summary>
    /// A minimal terminal emulator surface for a single <see cref="IProcessHandle"/>.
    /// v1 strips ANSI control sequences and renders plain text. It forwards keystrokes
    /// to the PTY using the byte sequences a real terminal would send (CR for Enter,
    /// DEL for Backspace, CSI sequences for arrows, control bytes for Ctrl+letter).
    /// </summary>
    public class TerminalView : View
    {
        private static readonly Regex AnsiRegex = new Regex(
            @"(?:\x1B[@-Z\\-_]|\x1B\[[0-?]*[ -/]*[@-~]|\x1B\][^\x07\x1B]*[\x07\x1B\\])",
            RegexOptions.Compiled);

        private readonly IProcessHandle _processHandle;
        private readonly IDisposable _subscription;
        private readonly List<string> _lines = new();
        private readonly StringBuilder _currentLine = new();
        private readonly Decoder _decoder = Encoding.UTF8.GetDecoder();
        private readonly int _maxLines = 1000;

        private int _lastCols;
        private int _lastRows;

        public TerminalView(IProcessHandle processHandle)
        {
            _processHandle = processHandle;
            CanFocus = true;

            _subscription = _processHandle.Output.Subscribe(data =>
            {
                var charCount = _decoder.GetCharCount(data, 0, data.Length);
                var chars = new char[charCount];
                _decoder.GetChars(data, 0, data.Length, chars, 0);

                var text = new string(chars);
                // Marshal back onto the UI thread; the read loop runs on a worker thread.
                Application.Invoke(() => AppendText(text));
            });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _subscription.Dispose();
            }

            base.Dispose(disposing);
        }

        private void AppendText(string text)
        {
            text = AnsiRegex.Replace(text, string.Empty);

            foreach (var c in text)
            {
                if (c == '\n')
                {
                    _lines.Add(_currentLine.ToString());
                    _currentLine.Clear();
                    if (_lines.Count > _maxLines)
                    {
                        _lines.RemoveAt(0);
                    }
                }
                else if (c == '\r')
                {
                    _currentLine.Clear();
                }
                else if (c == '\b')
                {
                    if (_currentLine.Length > 0)
                    {
                        _currentLine.Remove(_currentLine.Length - 1, 1);
                    }
                }
                else if (c == '\t')
                {
                    _currentLine.Append("    ");
                }
                else if (!char.IsControl(c))
                {
                    _currentLine.Append(c);
                }
            }
            SetNeedsDisplay();
        }

        public override void OnDrawContent(Rectangle contentRectangle)
        {
            base.OnDrawContent(contentRectangle);

            // Keep the PTY's window size in sync with the view so readline/ncurses
            // CLIs wrap and redraw at the right width.
            SyncPtySize();

            var height = Viewport.Height;
            var width = Viewport.Width;
            if (height <= 0 || width <= 0) return;

            // Clear stale glyphs before repainting (lines shrink as well as grow).
            for (int row = 0; row < height; row++)
            {
                Move(0, row);
                Driver?.AddStr(new string(' ', width));
            }

            // Reserve the last visible row for the line currently being typed/echoed.
            var visibleHistory = height - 1;
            var startLine = Math.Max(0, _lines.Count - visibleHistory);
            var rowsToDraw = Math.Min(visibleHistory, _lines.Count - startLine);

            for (int i = 0; i < rowsToDraw; i++)
            {
                Move(0, i);
                Driver?.AddStr(Clip(_lines[startLine + i], width));
            }

            Move(0, rowsToDraw);
            Driver?.AddStr(Clip(_currentLine.ToString(), width));
        }

        private static string Clip(string s, int width) =>
            s.Length <= width ? s : s.Substring(s.Length - width);

        private void SyncPtySize()
        {
            var cols = Viewport.Width;
            var rows = Viewport.Height;
            if (cols <= 0 || rows <= 0) return;
            if (cols == _lastCols && rows == _lastRows) return;
            _lastCols = cols;
            _lastRows = rows;
            _ = _processHandle.ResizeAsync(cols, rows);
        }

        public override bool OnKeyDown(Key keyEvent)
        {
            var toSend = Encode(keyEvent);
            if (toSend != null)
            {
                _ = _processHandle.WriteInputAsync(toSend);
                return true; // handled: don't let the key bubble to the menu/toplevel
            }

            return base.OnKeyDown(keyEvent);
        }

        private static string? Encode(Key key)
        {
            // Ctrl+<letter> -> control byte (Ctrl+C = 0x03, Ctrl+D = 0x04, ...).
            if (key.IsCtrl && key.IsKeyCodeAtoZ)
            {
                int letter = (int)(key.KeyCode & KeyCode.CharMask);
                return ((char)(letter & 0x1f)).ToString();
            }

            if (key == Key.Enter) return "\r";            // CR, as a real terminal sends
            if (key == Key.Backspace) return "\x7f";      // DEL, what most shells expect
            if (key == Key.Tab) return "\t";
            if (key == Key.Esc) return "\x1b";

            if (key == Key.CursorUp) return "\x1b[A";
            if (key == Key.CursorDown) return "\x1b[B";
            if (key == Key.CursorRight) return "\x1b[C";
            if (key == Key.CursorLeft) return "\x1b[D";
            if (key == Key.Home) return "\x1b[H";
            if (key == Key.End) return "\x1b[F";
            if (key == Key.Delete || key == Key.DeleteChar) return "\x1b[3~";
            if (key == Key.PageUp) return "\x1b[5~";
            if (key == Key.PageDown) return "\x1b[6~";

            // Printable character.
            if (key.AsRune != default && !char.IsControl((char)key.AsRune.Value))
            {
                return key.AsRune.ToString();
            }

            return null;
        }
    }
}
