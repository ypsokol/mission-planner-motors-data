using System;
using MotorGuard.Core;

namespace MotorGuard.Plugin
{
    internal enum HeaderButton { None = -1, Close = 0, Pin = 1, Menu = 2 }

    internal enum Dim { Normal = 0, Grey = 1 }

    /// <summary>Everything that is painted, rounded to what is visible. Two instances are swapped and diffed.</summary>
    internal sealed class ViewState
    {
        public const int Unknown = int.MinValue;
        public readonly int[] Curr = new int[MotorEngine.MaxMotors];
        public readonly int[] Temp = new int[MotorEngine.MaxMotors];
        public readonly int[] Peak = new int[MotorEngine.MaxMotors];
        public int AlarmMask;
        public FrameKind Frame = FrameKind.QuadX;
        public Dim Dim;
        public MessageKind Message;
        public LinkState Link = LinkState.NoLink;
        public bool Fault;
        public bool Pinned;
        public HeaderButton Hover = HeaderButton.None;
        public HeaderButton Pressed = HeaderButton.None;

        public ViewState()
        {
            for (int i = 0; i < MotorEngine.MaxMotors; i++) { Curr[i] = Unknown; Temp[i] = Unknown; Peak[i] = Unknown; }
            Message = MessageKind.NoLink;
            Dim = Dim.Grey;
        }

        public void CopyFrom(ViewState o)
        {
            Array.Copy(o.Curr, Curr, Curr.Length);
            Array.Copy(o.Temp, Temp, Temp.Length);
            Array.Copy(o.Peak, Peak, Peak.Length);
            Frame = o.Frame; AlarmMask = o.AlarmMask; Dim = o.Dim; Message = o.Message; Link = o.Link; Fault = o.Fault;
            Pinned = o.Pinned; Hover = o.Hover; Pressed = o.Pressed;
        }

        /// <summary>Fills the visible state from the engine.</summary>
        public void From(MotorEngine e)
        {
            for (int i = 0; i < MotorEngine.MaxMotors; i++)
            {
                Curr[i] = NumberText.Round(e.Current(i));
                Temp[i] = NumberText.Round(e.Temp(i));
                Peak[i] = NumberText.Round(e.Peak(i));
            }
            Frame = e.Frame;
            Fault = false;
            AlarmMask = e.AlarmMask;
            Message = e.Message;
            Link = e.Link;
            Dim = e.Link != LinkState.Live ? Dim.Grey : Dim.Normal;
        }

        /// <summary>Plugin error: the last values stay, greyed, without alarms. The next From() clears it.</summary>
        public void SetFault() { Fault = true; AlarmMask = 0; Dim = Dim.Grey; }

        /// <summary>True when any telemetry-driven value differs (the whole window is repainted then).
        /// Header state (pin, hover, pressed) is UI-thread only and repaints itself.</summary>
        public bool DataDiffers(ViewState o)
        {
            for (int i = 0; i < MotorEngine.MaxMotors; i++)
                if (Curr[i] != o.Curr[i] || Temp[i] != o.Temp[i] || Peak[i] != o.Peak[i]) return true;
            return Frame != o.Frame || AlarmMask != o.AlarmMask || Dim != o.Dim || Message != o.Message || Link != o.Link || Fault != o.Fault;
        }
    }
}
