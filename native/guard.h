#pragma once
#include <windows.h>
#include <algorithm>

// Binary layout shared with the installed APO. Only the sender owns this lock.
// The APO remains wait-free. A process exit still lets its watchdog expire.
struct SendBuffer {
    volatile LONG64 head, stamp;
    volatile LONG epoch, block;
    int reserved[10];
    float data[65536];
};
static_assert(offsetof(SendBuffer, data) == 64 && sizeof(SendBuffer) == 262208);

class SendGuard {
    SendBuffer* bus;
    SRWLOCK lock = SRWLOCK_INIT;
    HANDLE stop = nullptr, thread = nullptr;

    static DWORD WINAPI watch(void* opaque) {
        auto self = static_cast<SendGuard*>(opaque);
        while (WaitForSingleObject(self->stop, 30) == WAIT_TIMEOUT) {
            AcquireSRWLockExclusive(&self->lock);
            auto b = self->bus;
            const LONG64 now = GetTickCount64();
            // No managed callbacks or allocations. Replace stale audio with
            // silence, including the reader's 40 ms preroll on first attach.
            if (b->block && now - b->stamp >= 35) {
                const auto head = b->head;
                for (int i = -1920; i < 1920; ++i)
                    b->data[(head+i)&65535] = 0.f;
                InterlockedExchange64(&b->head, head+1920);
                InterlockedExchange64(&b->stamp, now);
            }
            ReleaseSRWLockExclusive(&self->lock);
        }
        return 0;
    }
public:
    explicit SendGuard(SendBuffer* b) : bus(b) {}
    bool start() {
        stop = CreateEventW(nullptr, TRUE, FALSE, nullptr);
        if (!stop) return false;
        thread = CreateThread(nullptr, 0, watch, this, 0, nullptr);
        return thread != nullptr;
    }
    void write(const float* samples, bool block) {
        AcquireSRWLockExclusive(&lock);
        const LONG64 head = bus->head;
        for (int i=0; i<480; ++i)
            bus->data[(head+i)&65535] = samples ? samples[i] : 0.f;
        InterlockedExchange(&bus->block, block ? 1 : 0);
        InterlockedExchange64(&bus->head, head+480);
        InterlockedExchange64(&bus->stamp, GetTickCount64());
        ReleaseSRWLockExclusive(&lock);
    }
    ~SendGuard() {
        if (thread) {
            SetEvent(stop);
            WaitForSingleObject(thread, INFINITE);
            CloseHandle(thread);
        }
        if (stop) CloseHandle(stop);
    }
};
