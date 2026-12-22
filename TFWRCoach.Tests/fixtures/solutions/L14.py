def value_here():
    v = measure()
    return -1 if v == None else v

def value_at(direction):
    v = measure(direction)
    return -1 if v == None else v

def sort_row():
    size = get_world_size()
    while get_pos_x() != 0:
        move(West)
    passes = 0
    while passes < size:
        i = 0
        while i < size - 1:
            if value_here() > value_at(East):
                swap(East)
            move(East)
            i += 1
        while get_pos_x() != 0:
            move(West)
        passes += 1

def sort_all_rows():
    size = get_world_size()
    for y in range(size):
        sort_row()
        move(North)

def sort_column():
    size = get_world_size()
    while get_pos_y() != 0:
        move(South)
    passes = 0
    while passes < size:
        i = 0
        while i < size - 1:
            if value_here() > value_at(North):
                swap(North)
            move(North)
            i += 1
        while get_pos_y() != 0:
            move(South)
        passes += 1

def sort_all_columns():
    size = get_world_size()
    for x in range(size):
        sort_column()
        move(East)

def plant_cacti():
    size = get_world_size()
    for x in range(size):
        for y in range(size):
            if get_ground_type() == Grounds.Grassland:
                till()
            if get_entity_type() == None:
                plant(Entities.Cactus)
            move(North)
        move(East)

def all_ready():
    size = get_world_size()
    ready = True
    for x in range(size):
        for y in range(size):
            if not can_harvest():
                ready = False
            move(North)
        move(East)
    return ready

while True:
    plant_cacti()
    while not all_ready():
        pass
    sort_all_rows()
    sort_all_columns()
    harvest()
