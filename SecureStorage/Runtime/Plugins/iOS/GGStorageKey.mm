#import <Foundation/Foundation.h>
#import <Security/Security.h>

extern "C" int GGStorageKey(const char *service, const char *account, unsigned char *bytes, int create)
{
    @autoreleasepool {
        if (!service || !account || !bytes) return errSecParam;
        NSDictionary *item = @{
            (__bridge id)kSecClass: (__bridge id)kSecClassGenericPassword,
            (__bridge id)kSecAttrService: [NSString stringWithUTF8String:service],
            (__bridge id)kSecAttrAccount: [NSString stringWithUTF8String:account]
        };
        NSMutableDictionary *query = [NSMutableDictionary dictionaryWithDictionary:item];
        if (create) {
            query[(__bridge id)kSecAttrAccessible] = (__bridge id)kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly;
            query[(__bridge id)kSecValueData] = [NSData dataWithBytes:bytes length:64];
            return SecItemAdd((__bridge CFDictionaryRef)query, NULL);
        }
        query[(__bridge id)kSecReturnData] = @YES;
        CFTypeRef value = NULL;
        OSStatus status = SecItemCopyMatching((__bridge CFDictionaryRef)query, &value);
        if (status != errSecSuccess) return status;
        NSData *data = (__bridge NSData *)value;
        if (data.length == 64) [data getBytes:bytes length:64];
        else status = errSecDecode;
        if (value) CFRelease(value);
        return status;
    }
}
