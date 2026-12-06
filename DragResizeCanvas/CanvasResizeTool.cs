using System;
using System.Collections.Generic;
using Mono.Addins;
using Pinta.Core;

namespace DragResizeCanvas;

/// <summary>
/// A tool that allows resizing the canvas by dragging handles on its edges.
/// </summary>
public sealed class CanvasResizeTool : BaseTool
{
	private readonly IWorkspaceService workspace;
	private readonly CanvasResizeHandle handle;
	private CompoundHistoryItem? hist;

	public CanvasResizeTool (IServiceProvider services) : base (services)
	{
		workspace = services.GetService<IWorkspaceService> ();
		handle = new CanvasResizeHandle (workspace);
	}

	public override string Name
		=> AddinManager.CurrentLocalizer.GetString ("Canvas Resize");

	public override string Icon
		=> "drag-resize-canvas-symbolic";

	public override string StatusBarText
		=> AddinManager.CurrentLocalizer.GetString (
			"Drag the handles on the canvas edges to resize the canvas.");

	public override Gdk.Cursor DefaultCursor
		=> GdkExtensions.CursorFromName (Pinta.Resources.StandardCursors.Default);

	public override int Priority
		=> 5;

	public override IEnumerable<IToolHandle> Handles
		=> [handle];

	protected override void OnActivated (Document? document)
	{
		base.OnActivated (document);

		if (document is null)
			return;

		handle.Rectangle = new RectangleD (0, 0, document.ImageSize.Width, document.ImageSize.Height);
		handle.Active = true;
		document.Workspace.Invalidate ();
	}

	protected override void OnDeactivated (Document? document, BaseTool? newTool)
	{
		base.OnDeactivated (document, newTool);

		// Cancel any in-progress preview and snap the handles back to the canvas bounds.
		handle.Active = false;
		handle.EndDrag ();

		if (document is not null) {
			if (hist is not null) {
				document.History.PushNewItem (hist);
				hist = null;
			}

			ResetHandlesToCanvas (document);
		}
	}

	protected override void OnMouseDown (Document document, ToolMouseEventArgs e)
	{
		// Ignore extra button clicks while dragging.
		if (handle.IsDragging)
			return;

		// Only start a drag if the mouse is on top of a handle.
		handle.BeginDrag (e.PointDouble, e.RootPoint);
	}

	protected override void OnMouseMove (Document document, ToolMouseEventArgs e)
	{
		if (!handle.IsDragging) {
			UpdateCursor (e.WindowPoint);
			return;
		}

		RectangleI handleDirtyRegion = handle.UpdateDragFromCanvasPoint (e.PointDouble, e.IsShiftPressed);
		document.Workspace.InvalidateWindowRect (handleDirtyRegion);
	}

	protected override void OnMouseUp (Document document, ToolMouseEventArgs e)
	{
		if (handle.IsDragging) {
			RectangleI handleDirtyRegion = handle.UpdateDragFromCanvasPoint (e.PointDouble, e.IsShiftPressed);
			document.Workspace.InvalidateWindowRect (handleDirtyRegion);

			// Apply the resize only after the final mouse position is known.
			ResizeCanvas (document);
			handle.EndDrag ();

			// Push the merged history item.
			if (hist is not null) {
				document.History.PushNewItem (hist);
				hist = null;
			}

			// Snap all eight handles back to the new canvas bounds.
			ResetHandlesToCanvas (document);
		}

		// Update the mouse cursor.
		UpdateCursor (e.WindowPoint);
	}

	/// <summary>
	/// Resizes the canvas to the previewed handle rectangle. The operation is
	/// applied once on release and recorded as a single history item.
	/// </summary>
	private void ResizeCanvas (Document document)
	{
		RectangleD rect = handle.Rectangle;

		Size newSize = new (
			Width: (int) Math.Round (rect.Width),
			Height: (int) Math.Round (rect.Height));

		if (newSize == document.ImageSize)
			return;

		// Determine which edge(s) are fixed, based on which handle is being dragged.
		Anchor anchor = handle.GetAnchor ();

		hist ??= new CompoundHistoryItem (
			Pinta.Resources.Icons.ImageResizeCanvas,
			AddinManager.CurrentLocalizer.GetString ("Resize Canvas"));

		document.ResizeCanvas (newSize, anchor, hist);

		handle.Rectangle = new RectangleD (0, 0, newSize.Width, newSize.Height);

		// Refresh the canvas after applying the resize.
		document.Workspace.Invalidate ();
	}

	/// <summary>
	/// Moves all eight handles so they sit exactly on the canvas bounds.
	/// </summary>
	private void ResetHandlesToCanvas (Document document)
	{
		handle.Rectangle = new RectangleD (0, 0, document.ImageSize.Width, document.ImageSize.Height);
		document.Workspace.Invalidate ();
	}

	private void UpdateCursor (PointD viewPos)
	{
		Gdk.Cursor? cursor = handle.Active ?
			handle.GetCursorAtPoint (viewPos) :
			null;

		SetCursor (cursor ?? DefaultCursor);
	}
}