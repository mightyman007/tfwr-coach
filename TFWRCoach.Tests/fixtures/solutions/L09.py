def flip_n(times):
    count = 0
    while count < times:
        do_a_flip()
        count += 1

def harvest_n(times):
    count = 0
    while count < times:
        if can_harvest():
            harvest()
        count += 1

flip_n(5)
harvest_n(3)
