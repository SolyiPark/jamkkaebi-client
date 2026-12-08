// 잠깨비 비밀값 보관(iOS Keychain). C# IosKeychainSecretStore(Scripts/UI/Common/IosKeychainSecretStore.cs)가 부른다.
// - 항목은 이 앱의 일반 암호(kSecClassGenericPassword)로, 서비스 이름은 "<번들 ID>.secrets", 계정 이름은 C#의 열쇠다.
// - 접근 범위는 "처음 잠금 해제한 뒤, 이 기기에서만"이다. 백업·다른 기기로 옮겨지지 않는다.
// - 돌려주는 숫자는 OSStatus다. 0이면 성공이고, 값과 열쇠는 어디에도 기록하지 않는다.
#import <Foundation/Foundation.h>
#import <Security/Security.h>
#include <stdlib.h>
#include <string.h>

static NSString *JamkkaebiKeychainService(void)
{
    NSString *bundle = [[NSBundle mainBundle] bundleIdentifier] ?: @"jamkkaebi";
    return [bundle stringByAppendingString:@".secrets"];
}

static NSMutableDictionary *JamkkaebiKeychainQuery(const char *key)
{
    NSMutableDictionary *query = [NSMutableDictionary dictionary];
    query[(__bridge id)kSecClass] = (__bridge id)kSecClassGenericPassword;
    query[(__bridge id)kSecAttrService] = JamkkaebiKeychainService();
    if (key != NULL) query[(__bridge id)kSecAttrAccount] = [NSString stringWithUTF8String:key];
    return query;
}

// 값을 넣는다. 같은 열쇠의 앞 값이 있으면 그 항목을 고쳐 쓰고, 없을 때만 새로 넣는다.
// 지운 뒤 넣으면 넣기가 실패하거나 그 사이에 앱이 꺼질 때 앞 값까지 잃으므로 지우지 않는다.
extern "C" int JamkkaebiKeychainSave(const char *key, const unsigned char *bytes, int length)
{
    if (key == NULL || bytes == NULL || length <= 0) return (int)errSecParam;

    NSMutableDictionary *query = JamkkaebiKeychainQuery(key);
    NSDictionary *changes = @{
        (__bridge id)kSecValueData: [NSData dataWithBytes:bytes length:(NSUInteger)length],
        (__bridge id)kSecAttrAccessible: (__bridge id)kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly
    };

    OSStatus updated = SecItemUpdate((__bridge CFDictionaryRef)query, (__bridge CFDictionaryRef)changes);
    if (updated != errSecItemNotFound) return (int)updated;

    [query addEntriesFromDictionary:changes];
    return (int)SecItemAdd((__bridge CFDictionaryRef)query, NULL);
}

// 값을 읽는다. 있으면 malloc으로 잡은 바이트를 돌려주고 C#이 JamkkaebiKeychainFree로 놓는다.
// 없으면 NULL과 errSecItemNotFound, 실패하면 NULL과 그 OSStatus를 status에 넣는다.
extern "C" unsigned char *JamkkaebiKeychainLoad(const char *key, int *length, int *status)
{
    *length = 0;
    if (key == NULL)
    {
        *status = (int)errSecParam;
        return NULL;
    }

    NSMutableDictionary *query = JamkkaebiKeychainQuery(key);
    query[(__bridge id)kSecReturnData] = @YES;
    query[(__bridge id)kSecMatchLimit] = (__bridge id)kSecMatchLimitOne;

    CFTypeRef result = NULL;
    OSStatus found = SecItemCopyMatching((__bridge CFDictionaryRef)query, &result);
    *status = (int)found;
    if (found != errSecSuccess || result == NULL) return NULL;

    NSData *data = (__bridge_transfer NSData *)result;
    if (data.length == 0) return NULL;
    unsigned char *copy = (unsigned char *)malloc(data.length);
    if (copy == NULL)
    {
        *status = (int)errSecAllocate;
        return NULL;
    }
    memcpy(copy, data.bytes, data.length);
    *length = (int)data.length;
    return copy;
}

extern "C" void JamkkaebiKeychainFree(unsigned char *bytes)
{
    free(bytes);
}

// 값을 지운다. key가 NULL이면 이 앱이 넣은 항목을 모두 지운다. 없으면 errSecItemNotFound다.
extern "C" int JamkkaebiKeychainDelete(const char *key)
{
    return (int)SecItemDelete((__bridge CFDictionaryRef)JamkkaebiKeychainQuery(key));
}
