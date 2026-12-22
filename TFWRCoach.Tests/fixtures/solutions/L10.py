def plant_trees():
    size = get_world_size()
    x = 0
    while x < size:
        y = 0
        while y < size:
            if (get_pos_x() + get_pos_y()) % 2 == 0:
                if can_harvest():
                    harvest()
                plant(Entities.Tree)
            move(North)
            y += 1
        move(East)
        x += 1

while True:
    plant_trees()
