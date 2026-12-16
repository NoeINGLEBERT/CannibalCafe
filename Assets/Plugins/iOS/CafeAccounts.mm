#import <Foundation/Foundation.h>
#import <Security/Security.h>
#import <GoogleSignIn/GoogleSignIn.h>
#import "UnityInterface.h"

extern "C" void CCSignIn(const char *receiver, const char *request, const char *client, const char *server)
{
    NSString *target = @(receiver), *requestId = @(request);
    NSString *clientId = @(client), *serverId = @(server);
    dispatch_async(dispatch_get_main_queue(), ^{
        void (^send)(NSString *) = ^(NSString *token) {
            NSString *reply = [NSString stringWithFormat:@"%@:%@", requestId, token ?: @""];
            UnitySendMessage(target.UTF8String, "OnGoogleIdentity", reply.UTF8String);
        };
        NSString *scheme = [[[clientId componentsSeparatedByString:@"."] reverseObjectEnumerator]
            .allObjects componentsJoinedByString:@"."];
        NSArray *types = [NSBundle.mainBundle objectForInfoDictionaryKey:@"CFBundleURLTypes"];
        BOOL registered = NO;
        for (NSDictionary *type in types)
            if ([type[@"CFBundleURLSchemes"] containsObject:scheme]) registered = YES;
        if (!registered) {
            send(nil);
            return;
        }
        GIDSignIn *google = GIDSignIn.sharedInstance;
        google.configuration = [[GIDConfiguration alloc] initWithClientID:clientId serverClientID:serverId];
        [google signInWithPresentingViewController:UnityGetGLViewController()
            completion:^(GIDSignInResult *result, NSError *error) {
                send(error ? nil : result.user.idToken.tokenString);
            }];
    });
}

extern "C" void CCOpenURL(const char *url)
{
    [GIDSignIn.sharedInstance handleURL:[NSURL URLWithString:@(url)]];
}

extern "C" void CCSignOut()
{
    [GIDSignIn.sharedInstance signOut];
}

static NSMutableDictionary *TicketQuery()
{
    return [@{
        (__bridge id)kSecClass: (__bridge id)kSecClassGenericPassword,
        (__bridge id)kSecAttrService: NSBundle.mainBundle.bundleIdentifier,
        (__bridge id)kSecAttrAccount: @"PlayFab.session"
    } mutableCopy];
}

extern "C" int CCSaveTicket(const char *ticket)
{
    NSMutableDictionary *query = TicketQuery();
    SecItemDelete((__bridge CFDictionaryRef)query);
    if (!ticket || !ticket[0]) return 0;
    query[(__bridge id)kSecAttrAccessible] = (__bridge id)kSecAttrAccessibleWhenUnlockedThisDeviceOnly;
    query[(__bridge id)kSecValueData] = [@(ticket) dataUsingEncoding:NSUTF8StringEncoding];
    return SecItemAdd((__bridge CFDictionaryRef)query, NULL);
}

extern "C" char *CCReadTicket()
{
    NSMutableDictionary *query = TicketQuery();
    query[(__bridge id)kSecReturnData] = @YES;
    CFTypeRef data = NULL;
    if (SecItemCopyMatching((__bridge CFDictionaryRef)query, &data) != errSecSuccess) return NULL;
    NSString *ticket = [[NSString alloc] initWithData:CFBridgingRelease(data) encoding:NSUTF8StringEncoding];
    return ticket ? strdup(ticket.UTF8String) : NULL;
}
