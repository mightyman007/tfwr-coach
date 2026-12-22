def flip_worker():
    for i in range(10):
        do_a_flip()

handle = spawn_drone(flip_worker)
wait_for(handle)
