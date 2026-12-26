using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Pathoschild.Stardew.Common;
using Pathoschild.Stardew.LookupAnything.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using Pathoschild.Stardew.LookupAnything.Framework.Lookups;
using StardewValley;

namespace Pathoschild.Stardew.LookupAnything.Components;

internal partial class LookupMenu
{
    private int DownIndex = -1;
    private Hit DownHit;
    private bool DragBar, Stopping;
    private int ThumbGrab, VelocityY;
    private long VelocityTime;
    private float Speed, Remainder;

    private int TargetIndex(Point p)
    {
        if (!this.isWithinBounds(p.X,p.Y))
            return this.Settings.AndroidCloseOutside ? this.Targets.Count : -1;
        for (int i = 0; i < this.Targets.Count; i++)
            if (this.Targets[i].Area.Contains(p))
                return i;
        return -1;
    }

    private Hit GetHit(int index) => index == this.Targets.Count
        ? new Hit(Control.Outside,Rectangle.Empty) : this.Targets[index];

    private void StartGesture(Point start)
    {
        this.Stopping = this.Speed != 0;
        this.Speed = this.Remainder = 0;
        this.DownIndex = this.TargetIndex(start);
        this.DownHit = this.DownIndex < 0 ? default : this.GetHit(this.DownIndex);
        this.VelocityTime = this.PressTime;
        this.VelocityY = start.Y;
        this.DragBar = !this.Stopping && this.Track.Contains(start);
        if (this.DragBar)
        {
            this.Dragging = true;
            this.ThumbGrab = this.Thumb.Contains(start) ? start.Y - this.Thumb.Top : this.Thumb.Height / 2;
            this.ScrollGesture(start, start.Y);
        }
    }

    private void ScrollGesture(Point start, int y)
    {
        if (this.DragBar)
        {
            this.CurrentScroll = DetailScroll.Offset(y - this.Track.Top - this.ThumbGrab, this.Track.Height - this.Thumb.Height, this.MaxScroll);
            return;
        }
        if (!this.Dragging)
            return;
        this.CurrentScroll = Math.Clamp(this.InitialScroll + start.Y - y, 0, this.MaxScroll);
        long now = Environment.TickCount64;
        long elapsed = now - this.VelocityTime;
        if (elapsed >= 8 && y != this.VelocityY)
        {
            this.Speed = Math.Clamp((this.VelocityY-y)*1000f/elapsed, -3200, 3200);
            this.VelocityY = y;
            this.VelocityTime = now;
        }
    }

    private void EndGesture(Point end)
    {
        long now = Environment.TickCount64;
        if (this.DragBar || !this.Settings.AndroidInertia || now - this.VelocityTime > 90 || Math.Abs(this.Speed) < 80)
            this.Speed = 0;
        int index = this.TargetIndex(end);
        if (!DetailScroll.Tap(this.DownIndex,index,this.Dragging,this.Stopping,now-this.PressTime,this.Settings.HoldTime))
            return;
        var hit = this.GetHit(index);
        if (this.DownHit.Kind != hit.Kind || this.DownHit.Area != hit.Area || !ReferenceEquals(this.DownHit.Value, hit.Value))
            return;
        this.Monitor.InterceptErrors("opening a detail", () => this.ActivateMobile(hit));
    }

    private void Animate(GameTime time)
    {
        if (this.PressOrigin.HasValue || this.Speed == 0)
            return;
        this.Remainder += DetailScroll.Fling(ref this.Speed,(float)time.ElapsedGameTime.TotalSeconds);
        int delta = (int)this.Remainder;
        this.Remainder -= delta;
        this.CurrentScroll = Math.Clamp(this.CurrentScroll+delta,0,this.MaxScroll);
        if (this.CurrentScroll == 0 || this.CurrentScroll == this.MaxScroll)
            this.Speed = 0;
    }

    private void ActivateMobile(Hit hit)
    {
        if (this.ExitOnNextTick)
            return;
        if (this.FindBox != null && hit.Kind is not (Control.Input or Control.Back))
            this.FindBox.Selected = false;
        switch (hit.Kind)
        {
            case Control.Back:
            case Control.Outside:
                this.GoBack();
                break;
            case Control.Close:
                this.CloseChain = true;
                this.QueueExit();
                break;
            case Control.Title:
                this.CurrentScroll = 0;
                break;
            case Control.Contents:
                if (this.Directory && this.FindBox == null)
                    this.GoBack();
                else
                    this.OpenTools(false);
                break;
            case Control.Find:
                this.OpenTools(true);
                break;
            case Control.Input:
                this.SelectFind();
                break;
            case Control.Link when hit.Value is ISubject linked:
                this.ShowNewPage(linked);
                break;
            case Control.Entity when hit.Value is { } entity:
                if (this.Registry.GetByEntity(entity,(entity as NPC)?.currentLocation) is { } subject)
                    this.ShowNewPage(subject);
                break;
            case Control.Row when hit.Value is SectionHeader section:
                this.ToggleSection(section);
                break;
            case Control.Row when hit.Value is ICustomField field:
                bool expanding = field.ExpandLink != null;
                if (field.TryGetLinkAt(hit.Area.Center.X, hit.Area.Center.Y, out var next))
                    this.ShowNewPage(next);
                else if (expanding)
                    this.RefreshRows();
                break;
        }
    }

    public override void receiveKeyPress(Keys key)
    {
        if (this.Mobile && key == Keys.Escape)
            this.GoBack();
        else
            base.receiveKeyPress(key);
    }
}
