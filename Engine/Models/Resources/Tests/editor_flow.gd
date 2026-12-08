extends SceneTree

var app
func _initialize():
    create_timer(20).timeout.connect(func(): quit(1))
    call_deferred("run")

func button(title):
    for node in app.find_children("*","Button",true,false):
        if node.text == title: return node
    assert(false,title)

func press(title):
    button(title).pressed.emit()

func mouse(p, index, down):
    root.warp_mouse(p)
    var ev=InputEventMouseButton.new()
    ev.position=p
    ev.global_position=p
    ev.button_index=index
    ev.pressed=down
    ev.button_mask=MOUSE_BUTTON_MASK_LEFT if down and index==MOUSE_BUTTON_LEFT else 0
    Input.parse_input_event(ev)
    Input.flush_buffered_events()

func motion(p, delta, mask):
    var ev=InputEventMouseMotion.new()
    ev.position=p
    ev.global_position=p
    ev.relative=delta
    ev.button_mask=mask
    Input.parse_input_event(ev)
    Input.flush_buffered_events()

func run():
    root.size=Vector2i(1920,1080) if OS.get_environment("LAB_WIDE")=="1" else Vector2i(1440,900)
    root.content_scale_size=root.size
    app=load("res://Main.tscn").instantiate()
    root.add_child(app)
    await process_frame
    press("＋  Новий експеримент")
    press("Створити карту →")
    await process_frame
    await process_frame
    var farm=button("Ферма")
    var parent=farm.get_parent()
    while not parent is ScrollContainer: parent=parent.get_parent()
    parent.ensure_control_visible(farm)
    await process_frame
    var canvas=app.find_child("DraftMap",true,false)
    var start=farm.get_global_rect().get_center()
    var center=canvas.get_global_rect().get_center()
    var unit=minf(canvas.size.x,canvas.size.y)/100
    var source=center+Vector2.ONE*unit*0.5
    motion(start,Vector2.ZERO,0)
    mouse(start,MOUSE_BUTTON_LEFT,true)
    motion(start+Vector2(14,0),Vector2(14,0),MOUSE_BUTTON_MASK_LEFT)
    motion(source,source-start-Vector2(14,0),MOUSE_BUTTON_MASK_LEFT)
    await process_frame
    motion(source+Vector2(1,0),Vector2(1,0),MOUSE_BUTTON_MASK_LEFT)
    assert(root.gui_is_dragging(),"palette did not begin drag")
    mouse(source,MOUSE_BUTTON_LEFT,false)
    assert(root.gui_is_drag_successful())
    await process_frame
    mouse(center,MOUSE_BUTTON_WHEEL_UP,true)
    var pan=Vector2(35,19)
    mouse(center,MOUSE_BUTTON_RIGHT,true)
    motion(center+pan,pan,MOUSE_BUTTON_MASK_RIGHT)
    mouse(center+pan,MOUSE_BUTTON_RIGHT,false)
    unit*=1.2
    source=center+pan+Vector2.ONE*unit*0.5
    var dest=source+Vector2(7,4)*unit
    mouse(source,MOUSE_BUTTON_LEFT,true)
    motion(dest,dest-source,MOUSE_BUTTON_MASK_LEFT)
    mouse(dest,MOUSE_BUTTON_LEFT,false)
    press("↶")
    press("↷")
    mouse(dest,MOUSE_BUTTON_LEFT,true)
    mouse(dest,MOUSE_BUTTON_LEFT,false)
    press("⌫")
    press("↶")
    mouse(dest,MOUSE_BUTTON_LEFT,true)
    mouse(dest,MOUSE_BUTTON_LEFT,false)
    press("Початковий запас…")
    var dialog=app.find_children("*","Window",false,false)[-1]
    var use=dialog.find_children("*","CheckBox",true,false)[0]
    use.button_pressed=true
    dialog.find_children("*","SpinBox",true,false)[0].value=777
    press("Застосувати")
    await process_frame
    press("Параметри карти")
    press("Створити карту →")
    var confirm=app.find_children("*","ConfirmationDialog",false,false)[0]
    confirm.canceled.emit()
    await process_frame
    press("До редактора")
    press("▶ Симуляція")
    await process_frame
    press("▸|")
    press("▣")
    var saves=OS.get_environment("RESOURCELAB_DATA").path_join("Saves")
    var entries=DirAccess.get_files_at(saves)
    assert(entries.size()==1,"use a fresh temporary Data copy")
    var state=JSON.parse_string(FileAccess.get_file_as_string(saves.path_join(entries[0]))).state
    assert(state.objects.size()==1,str(state.objects))
    assert(state.objects[0].typeId=="farm" and state.objects[0].cell==5457,str(state.objects))
    assert(state.definition.initialStocks.food[5457]==777)
    assert(state.hour==1)
    print("PASS native palette drag, zoom, pan, move, undo/redo, delete/undo, one farm at (57,54) in saved model after one hour")
    quit()
