import React, { useState, useEffect } from 'react';
import {
    Box,
    Typography,
    Grid,
    CircularProgress,
    Alert,
    Snackbar,
    Button,
} from '@mui/material';
import ArrowBackIcon from '@mui/icons-material/ArrowBack';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { getApiErrorMessage } from '../shared/utils/apiError';
import { useSearchParams } from 'react-router-dom';
import { messagesApi } from '../shared/api/messages';
import { MessageList } from '../components/Messages/MessageList';
import { MessageThread } from '../components/Messages/MessageThread';
import { MessageComposer } from '../components/Messages/MessageComposer';
import { ReportAbuseDialog } from '../components/Messages/ReportAbuseDialog';
import { ConfirmDialog } from '../components/Messages/ConfirmDialog';

const MessagesPage: React.FC = () => {
    const { t } = useTranslation(['common', 'chat']);
    const queryClient = useQueryClient();
    const [searchParams] = useSearchParams();
    const [selectedConversationId, setSelectedConversationId] = useState<number | null>(null);
    const [reportDialogOpen, setReportDialogOpen] = useState(false);
    const [confirmDialog, setConfirmDialog] = useState<{
        open: boolean;
        title: string;
        message: string;
        action: () => void;
    }>({ open: false, title: '', message: '', action: () => { } });
    const [snackbar, setSnackbar] = useState<{ open: boolean; message: string; severity: 'success' | 'error' }>({
        open: false,
        message: '',
        severity: 'success',
    });

    const { data: conversations, isLoading: conversationsLoading } = useQuery({
        queryKey: ['conversations'],
        queryFn: messagesApi.getConversations,
    });

    // Auto-select conversation when navigating from ?userId=X (e.g. from roommate detail page)
    useEffect(() => {
        const userIdParam = searchParams.get('userId');
        if (userIdParam && !conversationsLoading) {
            const targetUserId = parseInt(userIdParam, 10);
            if (!isNaN(targetUserId)) {
                setSelectedConversationId(targetUserId);
            }
        }
    }, [searchParams, conversationsLoading]);

    const { data: messages, isLoading: messagesLoading } = useQuery({
        queryKey: ['conversation-messages', selectedConversationId],
        queryFn: () => messagesApi.getConversationMessages(selectedConversationId!),
        enabled: !!selectedConversationId,
    });

    const sendMessageMutation = useMutation({
        mutationFn: ({ content, isSuperLike }: { content: string; isSuperLike?: boolean }) => {
            if (!selectedConversationId) throw new Error('No conversation selected');
            // Works for both existing conversations and new ones (sends first message)
            return messagesApi.sendMessage({
                receiverId: selectedConversationId,
                content,
                isSuperLike,
            });
        },
        onSuccess: () => {
            queryClient.invalidateQueries({ queryKey: ['conversation-messages', selectedConversationId] });
            queryClient.invalidateQueries({ queryKey: ['conversations'] });
        },
        onError: (err: unknown) => {
            setSnackbar({ open: true, message: getApiErrorMessage(err, t), severity: 'error' });
        },
    });

    const uploadFileMutation = useMutation({
        mutationFn: async (file: File) => {
            const selectedConversation = conversations?.find(c => c.otherUserId === selectedConversationId);
            if (!selectedConversation) throw new Error('No conversation selected');

            const uploaded = await messagesApi.uploadFile(file);

            return messagesApi.sendMessage({
                receiverId: selectedConversation.otherUserId,
                content: '',
                fileUrl: uploaded.fileUrl,
                fileName: uploaded.fileName,
                fileSize: uploaded.fileSize,
                fileType: uploaded.fileType,
            });
        },
        onSuccess: () => {
            queryClient.invalidateQueries({ queryKey: ['conversation-messages', selectedConversationId] });
            queryClient.invalidateQueries({ queryKey: ['conversations'] });
        },
        onError: (err: unknown) => {
            setSnackbar({
                open: true,
                message: getApiErrorMessage(err, t, {}, t('chat:fileUploadFailed')),
                severity: 'error',
            });
        },
    });

    const archiveMutation = useMutation({
        mutationFn: messagesApi.archiveConversation,
        onSuccess: () => {
            queryClient.invalidateQueries({ queryKey: ['conversations'] });
            setSnackbar({ open: true, message: t('chat:conversationArchived'), severity: 'success' });
        },
    });

    const unarchiveMutation = useMutation({
        mutationFn: messagesApi.unarchiveConversation,
        onSuccess: () => {
            queryClient.invalidateQueries({ queryKey: ['conversations'] });
            setSnackbar({ open: true, message: t('chat:conversationUnarchived'), severity: 'success' });
        },
    });

    const muteMutation = useMutation({
        mutationFn: messagesApi.muteConversation,
        onSuccess: () => {
            queryClient.invalidateQueries({ queryKey: ['conversations'] });
            setSnackbar({ open: true, message: t('chat:conversationMuted'), severity: 'success' });
        },
    });

    const unmuteMutation = useMutation({
        mutationFn: messagesApi.unmuteConversation,
        onSuccess: () => {
            queryClient.invalidateQueries({ queryKey: ['conversations'] });
            setSnackbar({ open: true, message: t('chat:conversationUnmuted'), severity: 'success' });
        },
    });

    const blockMutation = useMutation({
        mutationFn: messagesApi.blockUser,
        onSuccess: () => {
            queryClient.invalidateQueries({ queryKey: ['conversations'] });
            setSnackbar({ open: true, message: t('chat:userBlocked'), severity: 'success' });
        },
    });

    const unblockMutation = useMutation({
        mutationFn: messagesApi.unblockUser,
        onSuccess: () => {
            queryClient.invalidateQueries({ queryKey: ['conversations'] });
            setSnackbar({ open: true, message: t('chat:userUnblocked'), severity: 'success' });
        },
    });

    const deleteMutation = useMutation({
        mutationFn: messagesApi.deleteConversation,
        onSuccess: () => {
            queryClient.invalidateQueries({ queryKey: ['conversations'] });
            setSelectedConversationId(null);
            setSnackbar({ open: true, message: t('chat:conversationDeleted'), severity: 'success' });
        },
    });

    const reportMutation = useMutation({
        mutationFn: ({ messageId, reportedUserId, reason }: { messageId: number; reportedUserId: number; reason: string }) =>
            messagesApi.reportAbuse(messageId, reportedUserId, reason),
        onSuccess: () => {
            setSnackbar({ open: true, message: t('chat:reportSubmitted'), severity: 'success' });
        },
        onError: (err: unknown) => {
            setSnackbar({ open: true, message: getApiErrorMessage(err, t), severity: 'error' });
        },
    });

    const handleSelectConversation = (otherUserId: number) => {
        setSelectedConversationId(otherUserId);

        // Mark as read
        const conversation = conversations?.find(c => c.otherUserId === otherUserId);
        if (conversation?.lastMessage?.messageId) {
            messagesApi.markAsRead(conversation.lastMessage.messageId).then(() => {
                queryClient.invalidateQueries({ queryKey: ['conversations'] });
            });
        }
    };

    const handleBlock = (otherUserId: number) => {
        const conversation = conversations?.find(c => c.otherUserId === otherUserId);
        setConfirmDialog({
            open: true,
            title: t('chat:blockUser'),
            message: t('chat:blockUserConfirm', { userName: conversation?.otherUserName }),
            action: () => blockMutation.mutate(otherUserId),
        });
    };

    const handleDelete = (otherUserId: number) => {
        const conversation = conversations?.find(c => c.otherUserId === otherUserId);
        setConfirmDialog({
            open: true,
            title: t('chat:deleteConversation'),
            message: t('chat:deleteConversationConfirm', { userName: conversation?.otherUserName }),
            action: () => deleteMutation.mutate(otherUserId),
        });
    };

    const handleReport = (otherUserId: number) => {
        setSelectedConversationId(otherUserId);
        setReportDialogOpen(true);
    };

    const handleReportSubmit = (reason: string) => {
        const conversation = conversations?.find(c => c.otherUserId === selectedConversationId);
        if (conversation?.lastMessage) {
            reportMutation.mutate({
                messageId: conversation.lastMessage.messageId,
                reportedUserId: selectedConversationId!,
                reason,
            });
        }
    };

    if (conversationsLoading) {
        return (
            <Box sx={{ display: 'flex', justifyContent: 'center', alignItems: 'center', height: '100vh' }}>
                <CircularProgress />
            </Box>
        );
    }

    const selectedConversation = conversations?.find(c => c.otherUserId === selectedConversationId);

    return (
        <Box
            sx={{
                position: 'fixed',
                top: 64,
                left: 0,
                right: 0,
                bottom: 0,
                display: 'flex',
                flexDirection: 'column',
                bgcolor: 'background.default',
            }}
        >
            {/* Title Bar */}
            <Box sx={{ px: 3, py: 2, borderBottom: 1, borderColor: 'divider', bgcolor: 'background.paper' }}>
                <Typography variant="h5" component="h1">
                    {t('chat:messages')}
                </Typography>
            </Box>

            {/* Chat Container */}
            <Box sx={{ flexGrow: 1, display: 'flex', overflow: 'hidden' }}>
                <Grid container sx={{ height: '100%' }}>
                    {/* Conversations List */}
                    <Grid
                        item
                        xs={12}
                        md={4}
                        sx={{
                            // On a phone the list and the open conversation take turns on the screen.
                            display: { xs: selectedConversationId ? 'none' : 'block', md: 'block' },
                            borderRight: { md: 1 },
                            borderColor: 'divider',
                            overflow: 'auto',
                            height: '100%',
                            bgcolor: 'background.paper',
                        }}
                    >
                        {conversations && conversations.length > 0 ? (
                            <MessageList
                                conversations={conversations}
                                selectedConversationId={selectedConversationId || undefined}
                                onSelectConversation={handleSelectConversation}
                                onArchive={(id) => archiveMutation.mutate(id)}
                                onUnarchive={(id) => unarchiveMutation.mutate(id)}
                                onMute={(id) => muteMutation.mutate(id)}
                                onUnmute={(id) => unmuteMutation.mutate(id)}
                                onBlock={handleBlock}
                                onUnblock={(id) => unblockMutation.mutate(id)}
                                onDelete={handleDelete}
                                onReport={handleReport}
                            />
                        ) : (
                            <Box sx={{ p: 3, textAlign: 'center' }}>
                                <Typography color="text.secondary">
                                    {t('chat:noConversations')}
                                </Typography>
                            </Box>
                        )}
                    </Grid>

                    {/* Message Thread */}
                    <Grid
                        item
                        xs={12}
                        md={8}
                        sx={{
                            display: { xs: selectedConversationId ? 'flex' : 'none', md: 'flex' },
                            flexDirection: 'column',
                            height: '100%',
                            bgcolor: 'background.default',
                        }}
                    >
                        {selectedConversationId ? (
                            <>
                                <Box sx={{ display: { xs: 'block', md: 'none' }, px: 1, py: 0.5, borderBottom: 1, borderColor: 'divider' }}>
                                    <Button startIcon={<ArrowBackIcon />} onClick={() => setSelectedConversationId(null)}>
                                        {t('chat:backToConversations')}
                                    </Button>
                                </Box>
                                {messagesLoading ? (
                                    <Box sx={{ display: 'flex', justifyContent: 'center', alignItems: 'center', flexGrow: 1 }}>
                                        <CircularProgress />
                                    </Box>
                                ) : (
                                    <>
                                        {messages && messages.length > 0 ? (
                                            <MessageThread messages={messages} />
                                        ) : (
                                            <Box sx={{ display: 'flex', justifyContent: 'center', alignItems: 'center', flexGrow: 1 }}>
                                                <Typography color="text.secondary">
                                                    {t('chat:startConversation', { defaultValue: 'Send a message to start the conversation.' })}
                                                </Typography>
                                            </Box>
                                        )}
                                        <MessageComposer
                                            onSendMessage={(content, isSuperLike) => sendMessageMutation.mutate({ content, isSuperLike })}
                                            onSendFile={(file) => uploadFileMutation.mutate(file)}
                                            disabled={sendMessageMutation.isPending || uploadFileMutation.isPending}
                                        />
                                    </>
                                )}
                            </>
                        ) : (
                            <Box
                                sx={{
                                    display: 'flex',
                                    justifyContent: 'center',
                                    alignItems: 'center',
                                    flexGrow: 1,
                                }}
                            >
                                <Typography color="text.secondary">
                                    {t('chat:selectConversation')}
                                </Typography>
                            </Box>
                        )}
                    </Grid>
                </Grid>
            </Box>

            {/* Dialogs */}
            <ReportAbuseDialog
                open={reportDialogOpen}
                onClose={() => setReportDialogOpen(false)}
                onSubmit={handleReportSubmit}
                userName={selectedConversation?.otherUserName}
            />

            <ConfirmDialog
                open={confirmDialog.open}
                onClose={() => setConfirmDialog({ ...confirmDialog, open: false })}
                onConfirm={confirmDialog.action}
                title={confirmDialog.title}
                message={confirmDialog.message}
            />

            {/* Snackbar */}
            <Snackbar
                open={snackbar.open}
                autoHideDuration={3000}
                onClose={() => setSnackbar({ ...snackbar, open: false })}
            >
                <Alert severity={snackbar.severity} onClose={() => setSnackbar({ ...snackbar, open: false })}>
                    {snackbar.message}
                </Alert>
            </Snackbar>
        </Box>
    );
};

export default MessagesPage;
