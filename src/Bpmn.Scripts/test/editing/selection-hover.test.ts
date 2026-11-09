// @vitest-environment jsdom
import { describe, expect, it, vi } from 'vitest';
import { dia } from '@joint/core';

import { Selection } from '../../src/editing/selection.js';
import { SelectionView } from '../../src/editing/selection-view.js';

// The real handle needs a rendered paper; these tests only follow where it goes.
vi.mock('../../src/editing/connect-tool.js', () => ({ connectTool: () => ({ name: 'bpmn-connect' }) }));

interface FakeView {
  tools: unknown;
  readonly hasTools: () => boolean;
  readonly addTools: ReturnType<typeof vi.fn>;
  readonly removeTools: ReturnType<typeof vi.fn>;
}

function fixture(showConnectTool = true): {
  readonly view: SelectionView;
  readonly views: Map<string, FakeView>;
} {
  const graph = new dia.Graph();
  graph.addCells([
    new dia.Element({ type: 'test.Element', id: 'Task_1', bpmn: { elementType: 'task' } }),
    new dia.Element({ type: 'test.Element', id: 'Group_1', bpmn: { elementType: 'group' } }),
    new dia.Element({ type: 'test.Element', id: 'Task_2', bpmn: { elementType: 'task' } }),
    new dia.Link({ type: 'test.Link', id: 'Flow_1', source: { id: 'Task_1' }, target: { id: 'Task_2' }, bpmn: { elementType: 'sequenceFlow' } }),
  ]);

  const views = new Map<string, FakeView>();
  for (const cell of graph.getCells()) {
    const view: FakeView = {
      tools: null,
      hasTools: () => view.tools !== null,
      addTools: vi.fn((tools: unknown) => { view.tools = tools; }),
      removeTools: vi.fn(() => { view.tools = null; }),
    };
    views.set(String(cell.id), view);
  }

  const paper = {
    model: graph,
    findViewByModel: (cell: dia.Cell) => views.get(String(cell.id)),
  } as unknown as dia.Paper;

  return { view: new SelectionView(paper, showConnectTool), views };
}

describe('SelectionView hover', () => {
  it('offers the connect handle on a hovered element and takes it away again', () => {
    const { view, views } = fixture();
    const task = views.get('Task_1');

    view.hover('Task_1');
    expect(task?.addTools).toHaveBeenCalledTimes(1);

    view.hover(null);
    expect(task?.removeTools).toHaveBeenCalledTimes(1);
  });

  it('moves the handle when the hover moves to another element', () => {
    const { view, views } = fixture();

    view.hover('Task_1');
    view.hover('Task_2');

    expect(views.get('Task_1')?.removeTools).toHaveBeenCalledTimes(1);
    expect(views.get('Task_2')?.addTools).toHaveBeenCalledTimes(1);
  });

  it.each(['Group_1', 'Flow_1'])('offers nothing on %s, which a selection gives no connect handle either', (id) => {
    const { view, views } = fixture();

    view.hover(id);

    expect(views.get(id)?.addTools).not.toHaveBeenCalled();
  });

  it('offers nothing in read-only', () => {
    const { view, views } = fixture(false);

    view.hover('Task_1');

    expect(views.get('Task_1')?.addTools).not.toHaveBeenCalled();
  });

  it('keeps tools already there, so a connector drawn from the handle is not cut off', () => {
    const { view, views } = fixture();
    view.hover('Task_1');

    view.render(Selection.empty);

    expect(views.get('Task_1')?.addTools).toHaveBeenCalledTimes(1);
  });

  it('gives a re-rendered view its handle back', () => {
    const { view, views } = fixture();
    view.hover('Task_1');
    const task = views.get('Task_1');
    if (task !== undefined) task.tools = null;

    view.render(Selection.empty);

    expect(task?.addTools).toHaveBeenCalledTimes(2);
  });
});
