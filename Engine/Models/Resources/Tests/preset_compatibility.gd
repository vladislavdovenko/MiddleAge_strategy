extends SceneTree
var app
func _initialize():
    create_timer(8).timeout.connect(func(): quit(1))
    call_deferred("run")
func button(parent, title):
    for node in parent.find_children("*","Button",true,false):
        if node.text == title: return node
    return null
func run():
    var dimensions=OS.get_environment("LAB_TEST_SIZE").split("x")
    root.size=Vector2i(int(dimensions[0]),int(dimensions[1])) if dimensions.size()==2 else Vector2i(1440,900)
    root.content_scale_size=root.size
    root.content_scale_mode=Window.CONTENT_SCALE_MODE_CANVAS_ITEMS
    app = load("res://Main.tscn").instantiate()
    root.add_child(app)
    await process_frame
    await process_frame
    var tabs = app.find_children("*","TabContainer",true,false)[0]
    button(app,"＋  Новий експеримент").pressed.emit()
    assert(tabs.is_tab_disabled(1))
    var physics
    var terrain
    for picker in tabs.find_children("*","OptionButton",true,false):
        for i in picker.item_count:
            if picker.get_item_text(i)=="Конкурентні впливи": physics=picker
            if picker.get_item_text(i).begins_with("Поля впливу · демонстраційний"): terrain=picker
    assert(physics and terrain)
    var influence_index=index_of(physics,"InfluenceDemo")
    assert(physics.is_item_disabled(influence_index))
    var terrain_index=index_of(terrain,"InfluenceDemo")
    terrain.select(terrain_index)
    terrain.item_selected.emit(terrain_index)
    assert(not physics.is_item_disabled(influence_index))
    assert(physics.selected==influence_index)
    button(app,"Створити карту →").pressed.emit()
    button(app,"▶ Симуляція").pressed.emit()
    await process_frame
    assert(tabs.current_tab==1)
    button(app,"▸|").pressed.emit()
    assert(app.find_children("*","AcceptDialog",false,false).is_empty())
    print("PASS incompatible physics unavailable on standard terrain; influence world starts and advances")
    quit()
func index_of(picker, id):
    for i in picker.item_count:
        if picker.get_item_metadata(i)==id: return i
    return -1
